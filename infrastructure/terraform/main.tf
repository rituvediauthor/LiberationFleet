module "resource_group" {
  source = "./modules/resource-group"

  name     = local.names.resource_group
  location = var.location
  tags     = local.common_tags
}

resource "azurerm_user_assigned_identity" "app" {
  name                = local.names.identity
  resource_group_name = module.resource_group.name
  location            = module.resource_group.location
  tags                = local.common_tags
}

module "monitoring" {
  source = "./modules/monitoring"

  resource_group_name = module.resource_group.name
  location            = module.resource_group.location
  log_analytics_name  = local.names.law
  app_insights_name   = local.names.appi
  retention_in_days   = var.log_retention_days
  daily_quota_gb      = var.environment == "staging" ? 0.25 : 1
  tags                = local.common_tags
}

module "container_registry" {
  source = "./modules/container-registry"

  name                = local.names.acr
  resource_group_name = module.resource_group.name
  location            = module.resource_group.location
  sku                 = var.acr_sku
  tags                = local.common_tags
}

module "sql" {
  source = "./modules/sql"

  server_name         = local.names.sql_server
  database_name       = local.names.sql_database
  resource_group_name = module.resource_group.name
  location            = module.resource_group.location
  sku_name            = var.sql_sku_name
  max_size_gb         = var.sql_max_size_gb
  firewall_rules      = var.sql_firewall_rules
  tags                = local.common_tags
}

module "key_vault" {
  source = "./modules/key-vault"

  name                       = local.names.key_vault
  resource_group_name        = module.resource_group.name
  location                   = module.resource_group.location
  app_principal_id           = azurerm_user_assigned_identity.app.principal_id
  sql_connection_string      = module.sql.ado_net_connection_string
  purge_protection_enabled   = var.key_vault_purge_protection_enabled
  tags                       = local.common_tags
}

module "deep_freeze_storage" {
  source = "./modules/deep-freeze-storage"

  name                = local.names.deep_freeze_storage
  resource_group_name = module.resource_group.name
  location            = module.resource_group.location
  app_principal_id    = azurerm_user_assigned_identity.app.principal_id
  tags                = local.common_tags
}

resource "azurerm_key_vault_secret" "deep_freeze_connection" {
  name         = "MediaDeepFreeze-AzureConnectionString"
  value        = module.deep_freeze_storage.primary_connection_string
  key_vault_id = module.key_vault.id

  depends_on = [module.key_vault]
}

module "app_service" {
  source = "./modules/app-service"

  resource_group_name                    = module.resource_group.name
  location                               = module.resource_group.location
  service_plan_name                      = local.names.plan
  app_name                               = local.names.app
  managed_identity_id                    = azurerm_user_assigned_identity.app.id
  managed_identity_client_id             = azurerm_user_assigned_identity.app.client_id
  managed_identity_principal_id          = azurerm_user_assigned_identity.app.principal_id
  sku_name                               = var.app_service_sku
  # Staging: allow the app to unload so SQL can auto-pause. Production stays warm for SignalR.
  always_on                              = var.environment != "staging"
  docker_image_name                      = var.docker_image_name
  acr_login_server                       = module.container_registry.login_server
  acr_id                                 = module.container_registry.id
  # Staging Azure was previously left as Production; map explicitly so IsStaging() works.
  aspnetcore_environment                 = var.environment == "staging" ? "Staging" : "Production"
  app_public_url                         = local.app_public_url
  livekit_host                           = var.livekit_host
  application_insights_connection_string = module.monitoring.application_insights_connection_string
  key_vault_secret_uris                  = module.key_vault.secret_uris
  email_smtp_host                        = var.email_smtp_host
  email_smtp_port                        = var.email_smtp_port
  email_from_address                     = var.email_from_address
  email_from_name                        = var.email_from_name
  push_fcm_project_id                    = var.push_fcm_project_id
  push_apns_key_id                       = var.push_apns_key_id
  push_apns_team_id                      = var.push_apns_team_id
  push_apns_bundle_id                    = var.push_apns_bundle_id
  push_apns_use_sandbox                  = var.push_apns_use_sandbox
  extra_app_settings = merge(
    {
      "MediaDeepFreeze__Enabled"               = "true"
      "MediaDeepFreeze__AgeDays"               = "60"
      "MediaDeepFreeze__Provider"              = "azure"
      "MediaDeepFreeze__AzureContainerName"    = module.deep_freeze_storage.container_name
      "MediaDeepFreeze__AzureConnectionString" = "@Microsoft.KeyVault(SecretUri=${azurerm_key_vault_secret.deep_freeze_connection.versionless_id})"
      # Hide Fallible attribution app-wide for now (can re-enable later).
      "Client__ShowFallibleAttribution"        = "false"
      "Organization__LegalName"                = var.organization_legal_name
      "Organization__Ein"                      = var.organization_ein
      "Organization__MailingAddress"           = var.organization_mailing_address
    },
    var.environment == "staging" ? {
      # No idle SQL polling — sweeps run when related authenticated traffic arrives.
      "BackgroundJobs__ProposalTimer"                   = "OnActivity"
      "BackgroundJobs__GiftAutoVerify"                  = "OnActivity"
      "BackgroundJobs__MediaDeepFreeze"                 = "OnActivity"
      "BackgroundJobs__EventReminders"                  = "OnActivity"
      "BackgroundJobs__ContentReportRetentionEnabled"   = "false"
      "BackgroundJobs__ActivityDebounceSeconds"         = "120"
    } : {}
  )
  tags = local.common_tags
}
