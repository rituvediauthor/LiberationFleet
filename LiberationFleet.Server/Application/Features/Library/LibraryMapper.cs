using LiberationFleet.Server.Application.Common;
using LiberationFleet.Server.Application.Features.Crypto;
using LiberationFleet.Server.Application.Features.Crypto.Contracts;
using LiberationFleet.Server.Application.Features.Library.Contracts;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;

namespace LiberationFleet.Server.Application.Features.Library;

public static class LibraryMapper
{
    public static LibraryCategoryDto MapCategory(LibraryCategory category) =>
        new()
        {
            Id = category.Id,
            Name = category.Name
        };

    public static LibraryUnitListItemDto MapUnitListItem(LibraryUnit unit, int? viewerTier = null)
    {
        var isStock = LibraryOfferingRules.IsStockBased(unit.Offering);
        var remainingStock = unit.Offering.RemainingStock;
        var isOutOfStock = LibraryOfferingRules.IsOutOfStock(unit.Offering);
        if (viewerTier is int tier)
        {
            if (LibraryOfferingRules.UsesPerTierStock(unit.Offering))
            {
                remainingStock = LibraryOfferingRules.GetTierStock(unit.Offering, tier);
                isOutOfStock = LibraryOfferingRules.IsOutOfStockForTier(unit.Offering, tier);
            }
        }

        return new LibraryUnitListItemDto
        {
            UnitId = unit.Id,
            OfferingId = unit.OfferingId,
            CrewId = unit.Offering.CrewId,
            CrewName = unit.Offering.Crew?.Name ?? string.Empty,
            HolderUserId = isStock ? unit.Offering.CreatorUserId : unit.CurrentPossessorUserId,
            HolderUsername = UserDisplay.Name(
                isStock
                    ? unit.Offering.CreatorUser ?? unit.CurrentPossessorUser
                    : unit.CurrentPossessorUser),
            Title = unit.Offering.Title,
            DescriptionPreview = unit.Offering.DescriptionPreview,
            Categories = unit.Offering.Categories
                .Select(c => c.Category.Name)
                .OrderBy(name => name)
                .ToList(),
            ThumbnailResourceId = unit.Offering.ThumbnailResourceId,
            HasEncryptedContent = unit.Offering.HasEncryptedContent,
            IsAdultContent = unit.Offering.IsAdultContent,
            RemainingStock = remainingStock,
            QuantityNotApplicable = unit.Offering.QuantityNotApplicable,
            IsOutOfStock = isOutOfStock,
            OfferingKind = unit.Offering.Kind.ToString(),
            FulfillmentMode = unit.Offering.FulfillmentMode.ToString(),
            Visibility = unit.Offering.Visibility.ToString(),
            CountryCode = unit.Offering.CountryCode,
            AllowedZipCodes = AllowedZipCodeSync.GetOfferingZips(unit.Offering).ToList(),
            OfferingUnitCount = unit.Offering.Units
                .Count(u => !u.IsRetired && u.Status != LibraryUnitStatus.Broken)
        };
    }

    public static LibraryOfferingListItemDto MapOfferingListItem(LibraryOffering offering) =>
        new()
        {
            OfferingId = offering.Id,
            UnitId = offering.Units
                .Where(u => !u.IsRetired && u.Status != LibraryUnitStatus.Broken)
                .OrderBy(u => u.Id)
                .Select(u => (int?)u.Id)
                .FirstOrDefault()
                ?? offering.Units.OrderBy(u => u.Id).Select(u => (int?)u.Id).FirstOrDefault(),
            Title = offering.Title,
            DescriptionPreview = offering.DescriptionPreview,
            Categories = offering.Categories
                .Select(c => c.Category.Name)
                .OrderBy(name => name)
                .ToList(),
            ThumbnailResourceId = offering.ThumbnailResourceId,
            HasEncryptedContent = offering.HasEncryptedContent,
            IsAdultContent = offering.IsAdultContent,
            OfferingKind = offering.Kind.ToString(),
            FulfillmentMode = offering.FulfillmentMode.ToString(),
            Visibility = offering.Visibility.ToString(),
            RemainingStock = offering.RemainingStock,
            QuantityNotApplicable = offering.QuantityNotApplicable,
            IsOutOfStock = LibraryOfferingRules.IsOutOfStock(offering),
            ValuePerUnit = offering.ValuePerUnit,
            UnitLabel = offering.UnitLabel,
            RemainingStockTier1 = offering.RemainingStockTier1,
            RemainingStockTier2 = offering.RemainingStockTier2,
            RemainingStockTier3 = offering.RemainingStockTier3,
            RemainingStockTier4 = offering.RemainingStockTier4,
            RemainingStockTier5 = offering.RemainingStockTier5,
            RemainingStockTier6 = offering.RemainingStockTier6,
            MinimumViewerTier = offering.MinimumViewerTier,
            CountryCode = offering.CountryCode,
            AllowedZipCodes = AllowedZipCodeSync.GetOfferingZips(offering).ToList(),
            CreatedAt = offering.CreatedAt
        };

    public static LibraryUnitDetailDto MapUnitDetail(LibraryUnit unit, LibraryUnitViewerContextDto viewer, int? viewerTier = null)
    {
        var isStock = LibraryOfferingRules.IsStockBased(unit.Offering);
        var remainingStock = unit.Offering.RemainingStock;
        var isOutOfStock = LibraryOfferingRules.IsOutOfStock(unit.Offering);
        if (viewerTier is int tier && LibraryOfferingRules.UsesPerTierStock(unit.Offering))
        {
            remainingStock = LibraryOfferingRules.GetTierStock(unit.Offering, tier);
            isOutOfStock = LibraryOfferingRules.IsOutOfStockForTier(unit.Offering, tier);
        }

        return new LibraryUnitDetailDto
        {
            UnitId = unit.Id,
            OfferingId = unit.OfferingId,
            CrewId = unit.Offering.CrewId,
            CrewName = unit.Offering.Crew?.Name ?? string.Empty,
            HolderUserId = isStock ? unit.Offering.CreatorUserId : unit.CurrentPossessorUserId,
            HolderUsername = UserDisplay.Name(
                isStock
                    ? unit.Offering.CreatorUser ?? unit.CurrentPossessorUser
                    : unit.CurrentPossessorUser),
            Title = unit.Offering.Title,
            DescriptionPreview = unit.Offering.DescriptionPreview,
            Categories = unit.Offering.Categories
                .Select(c => c.Category.Name)
                .OrderBy(name => name)
                .ToList(),
            ThumbnailResourceId = unit.Offering.ThumbnailResourceId,
            HasEncryptedContent = unit.Offering.HasEncryptedContent,
            IsAdultContent = unit.Offering.IsAdultContent,
            UnitStatus = unit.Status.ToString(),
            ValuePerUnit = unit.Offering.ValuePerUnit,
            UnitLabel = unit.Offering.UnitLabel,
            RemainingStock = remainingStock,
            QuantityNotApplicable = unit.Offering.QuantityNotApplicable,
            IsOutOfStock = isOutOfStock,
            OfferingKind = unit.Offering.Kind.ToString(),
            FulfillmentMode = unit.Offering.FulfillmentMode.ToString(),
            Visibility = unit.Offering.Visibility.ToString(),
            BrokenPendingConfirmation = unit.BrokenPendingConfirmation,
            IsRetired = unit.IsRetired,
            CountryCode = unit.Offering.CountryCode,
            AllowedZipCodes = AllowedZipCodeSync.GetOfferingZips(unit.Offering).ToList(),
            Viewer = viewer
        };
    }

    public static LibraryRequestListItemDto MapRequestListItem(LibraryRequest request) =>
        new()
        {
            RequestId = request.Id,
            UnitId = request.UnitId,
            OfferingId = request.Unit.OfferingId,
            CrewId = request.Unit.Offering.CrewId,
            CrewName = request.Unit.Offering.Crew?.Name ?? string.Empty,
            HolderUserId = request.Unit.CurrentPossessorUserId,
            HolderUsername = UserDisplay.Name(request.Unit.CurrentPossessorUser),
            RequesterUserId = request.RequesterUserId,
            RequesterUsername = UserDisplay.Name(request.RequesterUser),
            Title = request.Unit.Offering.Title,
            DescriptionPreview = request.Unit.Offering.DescriptionPreview,
            PurposePreview = request.PurposePreview,
            Categories = request.Unit.Offering.Categories
                .Select(c => c.Category.Name)
                .OrderBy(name => name)
                .ToList(),
            ThumbnailResourceId = request.Unit.Offering.ThumbnailResourceId,
            HasEncryptedContent = request.Unit.Offering.HasEncryptedContent,
            IsAdultContent = request.Unit.Offering.IsAdultContent,
            HasEncryptedPurpose = request.HasEncryptedContent,
            Status = request.Status.ToString(),
            OfferingKind = request.Unit.Offering.Kind.ToString(),
            Quantity = request.Quantity,
            NeededByStart = request.NeededByStart,
            NeededByEnd = request.NeededByEnd,
            CreatedAt = request.CreatedAt
        };

    public static LibraryRequestDetailDto MapRequestDetail(
        LibraryRequest request,
        int viewerUserId,
        int openRequestCountOnUnit = 1) =>
        new()
        {
            RequestId = request.Id,
            UnitId = request.UnitId,
            OfferingId = request.Unit.OfferingId,
            CrewId = request.Unit.Offering.CrewId,
            CrewName = request.Unit.Offering.Crew?.Name ?? string.Empty,
            HolderUserId = request.Unit.CurrentPossessorUserId,
            HolderUsername = UserDisplay.Name(request.Unit.CurrentPossessorUser),
            RequesterUserId = request.RequesterUserId,
            RequesterUsername = UserDisplay.Name(request.RequesterUser),
            Title = request.Unit.Offering.Title,
            DescriptionPreview = request.Unit.Offering.DescriptionPreview,
            PurposePreview = request.PurposePreview,
            Categories = request.Unit.Offering.Categories
                .Select(c => c.Category.Name)
                .OrderBy(name => name)
                .ToList(),
            ThumbnailResourceId = request.Unit.Offering.ThumbnailResourceId,
            HasEncryptedContent = request.Unit.Offering.HasEncryptedContent,
            IsAdultContent = request.Unit.Offering.IsAdultContent,
            HasEncryptedPurpose = request.HasEncryptedContent,
            Status = request.Status.ToString(),
            OfferingKind = request.Unit.Offering.Kind.ToString(),
            Quantity = request.Quantity,
            NeededByStart = request.NeededByStart,
            NeededByEnd = request.NeededByEnd,
            CreatedAt = request.CreatedAt,
            IsPossessorView = LibraryRequestAccess.IsPossessor(request, viewerUserId),
            CanEdit = LibraryRequestAccess.IsRequester(request, viewerUserId)
                && request.Status == LibraryRequestStatus.Open,
            CanCancel = LibraryRequestAccess.IsRequester(request, viewerUserId)
                && (request.Status == LibraryRequestStatus.Open || request.Status == LibraryRequestStatus.Denied),
            CanComplete = LibraryRequestAccess.IsPossessor(request, viewerUserId)
                && request.Status == LibraryRequestStatus.Open,
            CanDeny = LibraryRequestAccess.IsPossessor(request, viewerUserId)
                && request.Status == LibraryRequestStatus.Open,
            CanUndeny = LibraryRequestAccess.IsPossessor(request, viewerUserId)
                && request.Status == LibraryRequestStatus.Denied,
            CanMessage = LibraryRequestAccess.CanMessage(request, viewerUserId),
            OpenRequestCountOnUnit = openRequestCountOnUnit
        };

    public static LibraryRequestMessageDto MapRequestMessage(
        LibraryRequestMessage message,
        EncryptedContentEnvelope? envelope) =>
        new()
        {
            Id = message.Id,
            AuthorUserId = message.AuthorUserId,
            AuthorUsername = UserDisplay.Name(message.AuthorUser),
            CreatedAt = message.CreatedAt,
            HasEncryptedContent = envelope is not null,
            EncryptedPayload = envelope is null ? null : CryptoMapper.MapPayload(envelope)
        };

    public static LibraryCreatorContributionGiftDto? MapContributionGift(CreatorContributionGiftDetails? details) =>
        details is null
            ? null
            : new LibraryCreatorContributionGiftDto
            {
                GiftId = details.GiftId,
                ContributorUserId = details.ContributorUserId,
                ContributorUsername = details.ContributorUsername,
                Amount = details.Amount,
                ItemTitle = details.ItemTitle,
                RecipientUserId = details.RecipientUserId,
                RecipientUsername = details.RecipientUsername,
                CrewGiftRecipientUserId = details.CrewGiftRecipientUserId
            };
}
