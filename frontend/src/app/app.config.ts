import { ApplicationConfig, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter } from '@angular/router';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { provideAnimationsAsync } from '@angular/platform-browser/animations/async';
import { providePrimeNG } from 'primeng/config';
import Aura from '@primeng/themes/aura';
import { ConfirmationService, MessageService } from 'primeng/api';
import { routes } from './app.routes';
import { tokenInterceptor } from './core/auth/token.interceptor';
import { erroHttpInterceptor } from './core/interceptors/erro-http.interceptor';

/** Locale PT para componentes com calendário (PrimeNG não traz preset pt-BR). */
const localePt = {
  firstDayOfWeek: 0,
  dayNames: ['Domingo', 'Segunda', 'Terça', 'Quarta', 'Quinta', 'Sexta', 'Sábado'],
  dayNamesShort: ['Dom', 'Seg', 'Ter', 'Qua', 'Qui', 'Sex', 'Sáb'],
  dayNamesMin: ['D', 'S', 'T', 'Q', 'Q', 'S', 'S'],
  monthNames: ['Janeiro', 'Fevereiro', 'Março', 'Abril', 'Maio', 'Junho', 'Julho', 'Agosto', 'Setembro', 'Outubro', 'Novembro', 'Dezembro'],
  monthNamesShort: ['Jan', 'Fev', 'Mar', 'Abr', 'Mai', 'Jun', 'Jul', 'Ago', 'Set', 'Out', 'Nov', 'Dez'],
  today: 'Hoje',
  clear: 'Limpar',
  emptyMessage: 'Nenhum resultado',
  emptyFilterMessage: 'Nenhum resultado',
};

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes),
    // Interceptors: token JWT (diferencial §9.2) + tratamento central de erros (§4.4).
    provideHttpClient(withInterceptors([tokenInterceptor, erroHttpInterceptor])),
    provideAnimationsAsync(),
    MessageService,
    ConfirmationService,
    // Operate: tema claro fixo, independente do modo escuro do sistema operacional.
    providePrimeNG({
      theme: { preset: Aura, options: { darkModeSelector: false } },
      translation: localePt,
    }),
  ],
};
