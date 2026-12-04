import { Component, computed, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { ConfirmDialogModule } from 'primeng/confirmdialog';
import { ToastModule } from 'primeng/toast';
import { AuthService } from './core/auth/auth.service';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, ToastModule, ConfirmDialogModule],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App {
  private readonly roteador = inject(Router);
  private readonly autenticacao = inject(AuthService);

  /** O shell esconde a navegação no login (a tela tem o próprio cartão). */
  readonly autenticado = computed(() => this.autenticacao.autenticado());

  sair(): void {
    this.autenticacao.sair();
    void this.roteador.navigate(['/login']);
  }
}
