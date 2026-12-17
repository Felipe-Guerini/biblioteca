# Biblioteca virtual escolar: documento do projeto

Data: 07/12/2026. Situação: aprovado em 07/12/2026.

Itens marcados com **(proposta)** foram decididos pelo Claude e podem ser mudados.

## Por quê

Controlar o acervo e os empréstimos de uma biblioteca escolar: quem pegou, qual livro, quando e se devolveu. Quem opera são os responsáveis pela biblioteca, muitos idosos. Segundo objetivo: servir de projeto de portfólio.

## Objetivos

- Fácil de aprender: letras grandes, poucas telas, ícone sempre com texto.
- Bonito, moderno e responsivo.
- Mostrar o que está disponível e o que está emprestado.
- Pesquisar livro.
- Funcionar sem internet, no PC da biblioteca.

## Fora do escopo

- Acesso de alunos ao sistema.
- Site na internet ou acesso por outros computadores.
- Multas, reservas, leitor de código de barras e capas dos livros **(proposta)**.

Seria um fracasso se funcionasse, mas a pessoa precisasse de ajuda para emprestar ou devolver um livro.

## Caminhos considerados

| Caminho | A favor | Contra |
|---|---|---|
| Django (Python) | Menos código, login pronto | Não atende o portfólio desejado |
| Next.js | Muitos componentes visuais | Mais peças, login por conta própria |
| Electron | Abre como programa | Pesado, difícil de levar para a rede |
| **React + C# (escolhido)** | Portfólio com front e back separados | Mais código e duas linguagens |

Escolha feita pelo usuário numa conversa lateral, substituindo o Django.

## Tecnologia

- Telas: React + TypeScript, criado com Vite **(proposta)**.
- API e login: C# com ASP.NET Core, .NET 10 (versão de suporte longo) **(proposta)**, e ASP.NET Core Identity com cookie.
- Dados: SQLite com Entity Framework Core.
- O C# entrega o React já compilado. A escola não instala Node nem .NET: publicação "self-contained".
- O sistema atende só o próprio PC (`localhost`) **(proposta)**.

## Instalação na escola

- Instalador único (Inno Setup) **(proposta)**, com atalho "Biblioteca" que inicia o sistema e abre o navegador.
- Banco e cópias em `%ProgramData%\Biblioteca`, fora da pasta do programa, para atualizar sem perder dados.
- Windows 10 ou 11 (a confirmar com a escola antes do instalador).
- Fontes e ícones vão dentro do programa.

## Dados

- **Livro:** título, autor, gênero, quantidade de exemplares.
- **Leitor:** nome, tipo (aluno, professor, funcionário), turma. Nada além disso (LGPD).
- **Empréstimo:** livro, leitor, data de saída, data prevista, data de devolução.
- **Administrador:** usuário e senha.

Regras:

- Disponíveis = exemplares sem empréstimo em aberto. Não empresta se for zero.
- Sem códigos de livro (decisão do usuário). O banco guarda a quantidade por livro.
- Prazo padrão de 14 dias, alterável em cada empréstimo **(proposta)**.
- Livro ou leitor com histórico é arquivado, não apagado **(proposta)**.
- Não dá para reduzir a quantidade abaixo do número emprestado.

## Telas

Layout aprovado. Referência atual: [mockup v3](../../design/mockup-v3.html). O React deve reproduzir esse visual.

- Acervo em lista, com um livrinho por exemplar (cheio na estante, tracejado emprestado).
- Emprestar, devolver e cadastrar abrem um painel lateral.
- No celular o menu vai para baixo.

- **Entrada:** login. No primeiro uso, cria o administrador.
- **Início:** busca, botões Emprestar, Devolver e Cadastrar, totais e atrasados. É o painel.
- **Acervo:** lista com livrinhos, busca por título, autor ou gênero (ignora acentos), filtros e cadastro.
- **Empréstimos:** em aberto, atrasados e histórico.
- **Leitores:** cadastro, busca e o que cada um já pegou.
- **Configurações** **(proposta)**: pasta da cópia de segurança, copiar agora, restaurar e trocar a senha.

Fluxos **(proposta)**: para emprestar, um passo de cada vez (livro, leitor, prazo); para devolver, procura pelo livro ou pelo nome, ou usa o botão Devolver nas listas. Emprestar e devolver podem ser desfeitos. Há um único administrador.

Erros e avisos em português simples, dizendo o que fazer. Pedir confirmação antes de arquivar.

## Segurança e cópia

- Senha guardada só como hash (Identity).
- Esqueceu a senha: redefinição por um utilitário no próprio PC, sem e-mail **(proposta)**.
- Cópia do banco uma vez por dia, ao abrir, numa pasta escolhida (pendrive ou Google Drive). Aviso se falhar. Tela para restaurar **(proposta)**.

- Bloqueio do login por 5 minutos após 5 senhas erradas **(proposta)**.
- Cabeçalhos de segurança e conferência de origem nos pedidos que gravam dados **(proposta)**.
- Registro de ações (quem emprestou, devolveu ou arquivou, e quando), visível em Configurações **(proposta)**.
- Verificação de dependências vulneráveis antes de cada versão e `SECURITY.md` com o que ficou de fora de propósito **(proposta)**.

## Portfólio

- No GitHub vão só código e dados inventados.
- Nunca subir banco real, cópias, senhas ou o nome da escola sem autorização.
- `.gitignore` cobre `*.db`, cópias e `.superpowers/`.

## Testes **(proposta)**

Testes automáticos das regras de empréstimo, devolução, disponibilidade e cópia de segurança.

## Ordem de construção

1. Base do projeto e login.
2. Livros, com busca.
3. Leitores.
4. Empréstimos e devoluções.
5. Painel inicial.
6. Segurança.
7. Cópia de segurança.
8. Instalador.

## A cargo de quem constrói

Organização das pastas, formato da API e bibliotecas auxiliares.

## Antes de começar

Instalar o .NET 10 SDK no PC de desenvolvimento. Node 24 e Git já estão instalados.
