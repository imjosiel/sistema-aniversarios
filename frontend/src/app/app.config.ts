import { ApplicationConfig, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter } from '@angular/router';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { provideAnimationsAsync } from '@angular/platform-browser/animations/async';
import { providePrimeNG } from 'primeng/config';
import Aura from '@primeng/themes/aura';
import { definePreset } from '@primeng/themes';
import { ESCALA_PRIMARIA, PALETA } from './core/theme/paleta';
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

/**
 * Preset PrimeNG Aura com a paleta de referência (Fase 12).
 * - primary: escala derivada só dos 6 tons (ver `core/theme/paleta.ts`).
 * - green: mesma escala — tags/toasts `success` usam a paleta, não o verde do Aura.
 * - red: tons/tintas do vermelho semântico #B42318, única exceção fora da
 *   paleta, só para estados de erro (`danger`). Atenção/info ficam no
 *   padrão do Aura (âmbar/azul), só em estados.
 * - surface: tintas da paleta (nada de cinza frio) — superfícies claras.
 */
const presetPaleta = definePreset(Aura, {
  primitive: {
    green: ESCALA_PRIMARIA,
    red: {
      50: '#FAF2F1',
      100: '#F6E5E3',
      200: '#ECC8C5',
      300: '#DD9C97',
      400: '#CA655D',
      500: '#B42318',
      600: '#9A2219',
      700: '#7F221A',
      800: '#65211C',
      900: '#54211C',
      950: '#3A201E',
    },
  },
  semantic: {
    primary: ESCALA_PRIMARIA,
    colorScheme: {
      light: {
        primary: {
          color: PALETA.acento,
          contrastColor: PALETA.claro,
          hoverColor: PALETA.musgo,
          activeColor: PALETA.profundo,
        },
        surface: {
          0: '#FFFFFF',
          50: '#F4FBF5',
          100: '#EBF7ED',
          200: '#E3F4E6',
          300: '#BFDCC7',
          400: '#8EB69B',
          500: '#5E8975',
          600: '#487664',
          700: '#235347',
          800: '#163832',
          900: '#0B2B26',
          950: '#051F20',
        },
        text: {
          color: PALETA.escuro,
          hoverColor: PALETA.escuro,
          mutedColor: PALETA.acento,
          hoverMutedColor: PALETA.musgo,
        },
        content: {
          background: '#FFFFFF',
          hoverBackground: '#EBF7ED',
          borderColor: '#B2CEBD',
          color: PALETA.escuro,
          hoverColor: PALETA.escuro,
        },
        formField: {
          background: '#FFFFFF',
          borderColor: '#B2CEBD',
          hoverBorderColor: '#91B2A2',
          focusBorderColor: PALETA.acento,
          invalidBorderColor: '#B42318',
          color: PALETA.escuro,
          placeholderColor: PALETA.acento,
        },
        highlight: {
          background: '#BFDCC7',
          focusBackground: '#BFDCC7',
          color: PALETA.escuro,
          focusColor: PALETA.escuro,
        },
      },
    },
  },
});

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
      theme: { preset: presetPaleta, options: { darkModeSelector: false } },
      translation: localePt,
    }),
  ],
};
