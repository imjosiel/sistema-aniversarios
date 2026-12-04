import { Routes } from '@angular/router';
import { authGuard } from './core/auth/auth.guard';

export const routes: Routes = [
  { path: 'login', loadComponent: () => import('./features/auth/pages/login').then(m => m.Login), title: 'Entrar' },
  { path: '', pathMatch: 'full', redirectTo: 'usuarios' },
  { path: 'usuarios', canActivate: [authGuard], loadComponent: () => import('./features/usuarios/pages/lista-usuarios').then(m => m.ListaUsuarios), title: 'Usuários' },
  { path: 'usuarios/novo', canActivate: [authGuard], loadComponent: () => import('./features/usuarios/pages/cadastro-usuario').then(m => m.CadastroUsuario), title: 'Novo usuário' },
  { path: 'usuarios/:id/editar', canActivate: [authGuard], loadComponent: () => import('./features/usuarios/pages/editar-usuario').then(m => m.EditarUsuario), title: 'Editar usuário' },
  { path: 'notificacoes', canActivate: [authGuard], loadComponent: () => import('./features/notificacoes/pages/notificacoes').then(m => m.Notificacoes), title: 'Notificações' },
];
