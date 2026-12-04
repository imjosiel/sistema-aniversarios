import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { MessageService } from 'primeng/api';
import { CadastroUsuario } from './cadastro-usuario';

/**
 * Regressão do bug do "true" no "Novo usuário": erroPessoal devolvia o
 * valor cru do erro do Angular (`required`/`email` são `true`,
 * `maxlength` é um objeto) e o template renderizava "true" ao lado de
 * cada campo — e mostrava o erro logo ao abrir o formulário vazio.
 */
describe('CadastroUsuario (erroPessoal)', () => {
  function configurar() {
    TestBed.configureTestingModule({
      imports: [CadastroUsuario],
      providers: [provideRouter([]), provideHttpClientTesting(), MessageService],
    });
    const fixture = TestBed.createComponent(CadastroUsuario);
    fixture.detectChanges();
    return { fixture, componente: fixture.componentInstance };
  }

  it('formulário vazio não mostra erro antes de tocar nos campos', () => {
    const { fixture, componente } = configurar();
    expect(componente.erroPessoal('nome')).toBeNull();
    expect(componente.erroPessoal('email')).toBeNull();
    expect(componente.erroPessoal('dataNascimento')).toBeNull();
    expect(fixture.nativeElement.querySelectorAll('.erro-texto').length).toBe(0);
  });

  it('após tocar, required vira mensagem com o nome do campo, nunca "true"', () => {
    const { componente } = configurar();
    componente.pessoal.markAllAsTouched();
    expect(componente.erroPessoal('nome')).toBe('Nome é obrigatório.');
    expect(componente.erroPessoal('sobrenome')).toBe('Sobrenome é obrigatório.');
    expect(componente.erroPessoal('genero')).toBe('Gênero é obrigatório.');
  });

  it('e-mail inválido vira "Informe um e-mail válido.", nunca "true"', () => {
    const { componente } = configurar();
    componente.pessoal.controls.email.setValue('nao-e-email');
    componente.pessoal.controls.email.markAsTouched();
    expect(componente.erroPessoal('email')).toBe('Informe um e-mail válido.');
  });

  it('maxlength usa o requiredLength, nunca "[object Object]"', () => {
    const { componente } = configurar();
    componente.pessoal.controls.nome.setValue('x'.repeat(101));
    componente.pessoal.controls.nome.markAsTouched();
    expect(componente.erroPessoal('nome')).toBe('Máximo de 100 caracteres.');
  });

  it('data de nascimento no futuro usa a mensagem do validador customizado', () => {
    const { componente } = configurar();
    const amanha = new Date();
    amanha.setDate(amanha.getDate() + 1);
    componente.pessoal.controls.dataNascimento.setValue(amanha);
    componente.pessoal.controls.dataNascimento.markAsTouched();
    expect(componente.erroPessoal('dataNascimento')).toBe('A data de nascimento não pode ser no futuro.');
  });

  it('erro do servidor aparece mesmo sem o campo ter sido tocado', () => {
    const { componente } = configurar();
    componente.errosPessoais.set({ email: ['E-mail já cadastrado.'] });
    expect(componente.erroPessoal('email')).toBe('E-mail já cadastrado.');
  });

  it('no template, após tocar, nenhum erro exibe "true"', () => {
    const { fixture, componente } = configurar();
    componente.pessoal.markAllAsTouched();
    fixture.detectChanges();
    const textos = [...fixture.nativeElement.querySelectorAll('.erro-texto')].map((el: Element) => el.textContent?.trim());
    expect(textos.length).toBeGreaterThan(0);
    expect(textos).not.toContain('true');
    expect(textos).not.toContain('[object Object]');
    expect(textos).toContain('Nome é obrigatório.');
  });
});
