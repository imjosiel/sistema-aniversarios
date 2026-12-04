import { Routes } from '@angular/router';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'usuarios' },
  { path: 'usuarios', loadComponent: () => import('./features/usuarios/pages/lista-usuarios').then(m => m.ListaUsuarios), title: 'Usuários' },
  { path: 'usuarios/novo', loadComponent: () => import('./features/usuarios/pages/cadastro-usuario').then(m => m.CadastroUsuario), title: 'Novo usuário' },
  { path: 'usuarios/:id/editar', loadComponent: () => import('./features/usuarios/pages/editar-usuario').then(m => m.EditarUsuario), title: 'Editar usuário' },
  { path: 'notificacoes', loadComponent: () => import('./features/notificacoes/pages/notificacoes').then(m => m.Notificacoes), title: 'Notificações' },
];
