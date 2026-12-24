import { HTTP_INTERCEPTORS, provideHttpClient, withInterceptorsFromDi } from '@angular/common/http';
import { ApplicationConfig } from '@angular/core';
import { provideRouter, TitleStrategy, withInMemoryScrolling, withPreloading } from '@angular/router';
import { routes } from './app.routes';
import { AuthInterceptor } from './services/auth.interceptor';
import { ApiBaseUrlInterceptor } from './services/api-base-url.interceptor';
import { ViewerLocationInterceptor } from './services/viewer-location.interceptor';
import { APP_ENVIRONMENT } from './config/app-environment';
import { environment } from '../environments/environment';
import { LiberationFleetTitleStrategy } from './services/liberation-fleet-title.strategy';
import { IdlePreloadStrategy } from './routing/idle-preload.strategy';

export const appConfig: ApplicationConfig = {
  providers: [
    provideRouter(
      routes,
      withInMemoryScrolling({ anchorScrolling: 'enabled' }),
      withPreloading(IdlePreloadStrategy)
    ),
    { provide: TitleStrategy, useClass: LiberationFleetTitleStrategy },
    { provide: APP_ENVIRONMENT, useValue: environment },
    provideHttpClient(withInterceptorsFromDi()),
    {
      provide: HTTP_INTERCEPTORS,
      useClass: ApiBaseUrlInterceptor,
      multi: true
    },
    {
      provide: HTTP_INTERCEPTORS,
      useClass: AuthInterceptor,
      multi: true
    },
    {
      provide: HTTP_INTERCEPTORS,
      useClass: ViewerLocationInterceptor,
      multi: true
    }
  ]
};
