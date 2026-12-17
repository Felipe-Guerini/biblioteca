# Biblioteca Escolar: plano de construção

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Sistema local para controlar acervo, leitores e empréstimos de uma biblioteca escolar, fácil para quem tem pouca prática com computador.

**Architecture:** Um programa ASP.NET Core atende só em `localhost`, expõe uma API em `/api` e entrega o React já compilado a partir de `wwwroot`. Os dados ficam num arquivo SQLite fora da pasta do programa.

**Tech Stack:** .NET 10, ASP.NET Core (minimal APIs), ASP.NET Core Identity, EF Core + SQLite, xUnit; React + TypeScript, Vite, React Router, Vitest + Testing Library; Inno Setup.

**Spec:** `docs/superpowers/specs/2026-12-07-biblioteca-design.md`. Visual: `docs/design/mockup-v3.html`.

## Como trabalhar

- O usuário está aprendendo: antes de cada tarefa, explicar em poucas linhas o que ela faz; ao final, mostrar funcionando.
- Pedir confirmação antes de comandos que alterem ou apaguem arquivos. Aprovar uma tarefa cobre os arquivos listados nela.
- Responder em português; comandos para PowerShell.
- Consultar o context7 antes de usar uma API de biblioteca.

## Global Constraints

- .NET 10; Node 24; Windows 10 ou 11.
- Textos da tela em português simples. Código (nomes) em inglês.
- Funciona sem internet: nenhuma fonte, ícone ou script vindo de fora.
- Escuta apenas `http://localhost:5280`.
- Dados em `%ProgramData%\Biblioteca` (chave de configuração `DataDir` troca a pasta).
- Letra base 18px; ícone sempre acompanhado de texto; sem rolagem horizontal em 375px.
- Visual do mockup v3: cores `--navy:#1d2b53`, `--stamp:#a61e35`, `--paper:#eef4f3`, `--line:#c5d8d5`, `--green:#14604f`, `--soft:#4b567a`; fontes Atkinson Hyperlegible (texto) e Bitter (títulos).
- Sem códigos de livro. Prazo padrão 14 dias. Um único administrador.
- Leitor guarda só nome, tipo e turma.
- Nada de dados reais, senhas, banco ou nome da escola no Git.
- Erros da API: `{ "error": "frase em português dizendo o que fazer" }` com 400, 401, 403, 404, 409 ou 429. Erro inesperado: 500 com "Algo deu errado. Tente de novo.", sem detalhes técnicos.
- Limites de tamanho: título 200, autor 120, gênero 60, nome 120, turma 30 caracteres; corpo do pedido até 100 KB.

## Review Focus

1. Dois cliques no último exemplar: só um empréstimo é criado (Task 6).
2. Atalho clicado com o sistema já aberto: abre o navegador, sem erro (Task 10).
3. Pendrive ou pasta da cópia ausente: o sistema abre e avisa (Task 9).
4. Busca com acento, maiúscula ou espaços sobrando encontra o livro (Task 4).
5. Sessão vencida no meio de um cadastro: volta ao login com aviso, sem perder em silêncio (Task 3).

## Estrutura

```text
Biblioteca.slnx
backend/Biblioteca.Api/
  Program.cs                 composição
  Data/AppDbContext.cs       banco; Data/Migrations/
  Common/                    AppPaths, TextNormalizer, ApiError
  Features/Auth|Books|Readers|Loans|Summary|Audit|Backup/   um grupo de rotas por pasta
backend/Biblioteca.Tests/    um arquivo de teste por pasta de Features
scripts/check-deps.ps1       verifica dependências vulneráveis
SECURITY.md                  o que foi protegido e o que ficou de fora
frontend/src/
  api/client.ts, api/types.ts
  components/                Layout, Panel, Picker, Toast, Icon
  pages/                     Login, Home, Books, Loans, Readers, Settings
  styles.css
installer/biblioteca.iss
```

Comandos de teste:

```powershell
dotnet test
```

```powershell
npm --prefix frontend test -- --run
```

---

### Task 1: Base do projeto

**Files:** Create `.gitignore`, `Biblioteca.slnx`, `backend/Biblioteca.Api/{Program.cs,Common/AppPaths.cs,Common/ApiError.cs,Data/AppDbContext.cs}`, `backend/Biblioteca.Tests/{ApiFactory.cs,HealthTests.cs}`.

**Interfaces — Produces:**
- `AppPaths(string dataDir)` com `string DataDir`, `string DatabaseFile` (`biblioteca.db`), `string SettingsFile` (`settings.json`). Registrado como singleton.
- `static IResult ApiError.BadRequest(string msg)`, `.NotFound(msg)`, `.Conflict(msg)`.
- `ApiFactory : WebApplicationFactory<Program>`: pasta temporária em `DataDir`, `FakeTimeProvider Clock` iniciado em 2026-12-07 12:00; apaga a pasta no fim (`SqliteConnection.ClearAllPools()` antes).

- [ ] **Step 1:** Pedir ao usuário para instalar o SDK e confirmar:

```powershell
winget install Microsoft.DotNet.SDK.10
```

```powershell
dotnet --list-sdks
```

Expected: uma linha começando com `10.`.
- [ ] **Step 2:** `git init`; `.gitignore` com `bin/`, `obj/`, `node_modules/`, `dist/`, `backend/Biblioteca.Api/wwwroot/`, `*.db`, `*.db-*`, `settings.json`, `publish/`, `installer/Output/`, `.superpowers/`.
- [ ] **Step 3:** Criar solução, projeto `web`, projeto `xunit` e referências. Pacotes: `Microsoft.EntityFrameworkCore.Sqlite`, `Microsoft.EntityFrameworkCore.Design`, `Microsoft.AspNetCore.Identity.EntityFrameworkCore` (API); `Microsoft.AspNetCore.Mvc.Testing`, `Microsoft.Extensions.TimeProvider.Testing` (testes).
- [ ] **Step 4:** Teste que falha, em `HealthTests.cs`:

```csharp
[Fact] public async Task Health_returns_ok_and_creates_database()
{
    var res = await factory.CreateClient().GetAsync("/api/health");
    Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    Assert.True(File.Exists(factory.DatabaseFile));
}
```

- [ ] **Step 5:** `dotnet test` → FAIL.
- [ ] **Step 6:** Implementar: `Program.cs` registra `AppPaths`, `TimeProvider.System`, `AppDbContext` (SQLite), aplica `Database.Migrate()` ao iniciar, mapeia `GET /api/health`, serve `wwwroot` com `MapFallbackToFile("index.html")`. `/api/*` desconhecido responde 404, não o `index.html`. Criar a migração `Initial`.
- [ ] **Step 7:** `dotnet test` → PASS.
- [ ] **Step 8:** Commit `chore: base do projeto`.

### Task 2: Login (API)

**Files:** Create `Features/Auth/AuthEndpoints.cs`, `Biblioteca.Tests/AuthTests.cs`. Modify `Program.cs`, `AppDbContext.cs` (vira `IdentityDbContext`).

**Interfaces — Produces:**
- `GET /api/auth/status` → `{ setupNeeded: bool, userName: string|null }`
- `POST /api/auth/setup` `{ userName, password }` (409 se já houver administrador)
- `POST /api/auth/login` `{ userName, password }`; `POST /api/auth/logout`
- `POST /api/auth/password` `{ current, next }`
- `ApiFactory.CreateLoggedClientAsync(): Task<HttpClient>`

- [ ] **Step 1:** Testes:

```csharp
Fresh_install_needs_setup                // status.setupNeeded == true
Setup_logs_in_the_admin                  // status.userName == "maria"
Second_setup_is_rejected                 // 409
Wrong_password_returns_401_in_portuguese // error == "Usuário ou senha incorretos."
Protected_route_without_login_returns_401 // GET /api/books -> 401, sem redirecionamento
```

- [ ] **Step 2:** `dotnet test` → FAIL.
- [ ] **Step 3:** Implementar. Senha mínima de 6 caracteres, sem exigir símbolos ou maiúsculas. Cookie `HttpOnly`, `SameSite=Strict`, validade 12h deslizante; eventos de redirecionamento devolvem 401/403. Todo `/api` exige login, menos `health`, `status`, `setup`, `login`. `AllowedHosts` = `localhost`. Migração `Identity`.
- [ ] **Step 4:** `dotnet test` → PASS. Commit `feat: login do administrador`.

### Task 3: Base das telas e login

**Files:** Create `frontend/` (template `react-ts`), `src/styles.css`, `src/api/client.ts`, `src/components/{Layout,Icon,Panel,Toast}.tsx`, `src/pages/Login.tsx`, `src/App.test.tsx`. Modify `vite.config.ts`.

**Interfaces — Produces:**
- `api<T>(path: string, init?: { method?: string; body?: unknown }): Promise<T>`; lança `ApiFailure(status, message)`; em 401 dispara o evento `session-expired`.
- `<Panel title open onClose>`: painel lateral sobre `<dialog>`.
- `useToast(): (message: string, undo?: () => Promise<void>) => void`; some em 8s.
- `<Layout>`: menu Início, Acervo, Empréstimos, Leitores, Configurações; embaixo em telas ≤760px.

- [ ] **Step 1:** Criar o projeto; instalar `react-router-dom`, `@fontsource/atkinson-hyperlegible`, `@fontsource/bitter`, `vitest`, `jsdom`, `@testing-library/react`, `@testing-library/user-event`. Vite: `server.proxy['/api'] = 'http://localhost:5280'`, `build.outDir = '../backend/Biblioteca.Api/wwwroot'`.
- [ ] **Step 2:** Testes (com `fetch` simulado):

```tsx
it('mostra "Criar administrador" no primeiro uso')
it('mostra o erro do servidor quando a senha está errada')
it('volta ao login com "Sua sessão terminou. Entre de novo." quando a API responde 401')
```

- [ ] **Step 3:** Rodar → FAIL.
- [ ] **Step 4:** Implementar, copiando o CSS do mockup v3 para `styles.css`. A tela de primeiro uso pede a senha duas vezes.
- [ ] **Step 5:** Testes → PASS; `npm --prefix frontend run build` sem erros.
- [ ] **Step 6:** Mostrar no navegador em 1280px e 375px. Commit `feat: layout e login`.

### Task 4: Livros

**Files:** Create `Common/TextNormalizer.cs`, `Features/Books/{Book.cs,BookEndpoints.cs}`, `BookTests.cs`, `pages/Books.tsx`, `pages/Books.test.tsx`, `api/types.ts`.

**Interfaces — Produces:**
- `static string TextNormalizer.Normalize(string s)`: minúsculas, sem acento, espaços reduzidos.
- `Book { int Id; string Title; string Author; string Genre; int Copies; bool Archived; string SearchText }`
- `BookDto { id, title, author, genre, copies, available }`; entrada `{ title, author, genre, copies }`.
- `GET /api/books?q=&filter=all|available|out`, `POST`, `PUT /api/books/{id}`, `DELETE /api/books/{id}` (arquiva).
- Até a Task 6, `available == copies`.

- [ ] **Step 1:** Testes:

```csharp
Search_ignores_accents_case_and_spaces   // "  PRINCIPE " acha "O Pequeno Príncipe"
Search_matches_author_and_genre
Rejects_blank_title_and_copies_outside_1_to_999   // 400
Rejects_duplicate_title_and_author       // 409 "Esse livro já está cadastrado. Altere a quantidade."
Archived_book_leaves_the_list
```

- [ ] **Step 2:** FAIL → implementar (migração `Books`) → PASS.
- [ ] **Step 3:** Testes da tela:

```tsx
it('mostra "2 de 3 na estante" e um livrinho por exemplar')
it('mostra "Nenhum livro com essa busca. Confira o nome." quando vazio')
it('cadastra pelo painel e avisa "Livro cadastrado"')
```

- [ ] **Step 4:** Implementar Acervo: busca com título "Procurar um livro", filtros Todos / Disponíveis / Todos emprestados, painel de cadastro e edição (gênero com sugestões dos já usados), arquivar com confirmação citando o título.
- [ ] **Step 5:** PASS; mostrar funcionando. Commit `feat: acervo`.

### Task 5: Leitores

**Files:** Create `Features/Readers/{Reader.cs,ReaderEndpoints.cs}`, `ReaderTests.cs`, `pages/Readers.tsx`, `pages/Readers.test.tsx`.

**Interfaces — Produces:**
- `enum ReaderType { Student, Teacher, Staff }` (JSON em texto: `student|teacher|staff`)
- `ReaderDto { id, name, type, className: string|null }`
- `GET /api/readers?q=`, `POST`, `PUT /api/readers/{id}`, `DELETE` (arquiva).

- [ ] **Step 1:** Testes:

```csharp
Student_without_class_is_rejected        // 400 "Informe a turma do aluno."
Teacher_without_class_is_accepted
Search_ignores_accents
Archived_reader_leaves_the_list
```

```tsx
it('esconde o campo turma para professor e funcionário')
it('cadastra e avisa "Leitor cadastrado"')
```

- [ ] **Step 2:** FAIL → implementar (migração `Readers`; tela mostra Aluno, Professor, Funcionário) → PASS.
- [ ] **Step 3:** Commit `feat: leitores`.

### Task 6: Empréstimos e devoluções

**Files:** Create `Features/Loans/{Loan.cs,LoanService.cs,LoanEndpoints.cs}`, `LoanTests.cs`, `components/{Picker,LendPanel,ReturnPanel}.tsx`, `components/LendPanel.test.tsx`. Modify `BookEndpoints.cs`, `ReaderEndpoints.cs`, `Books.tsx`.

**Interfaces — Produces:**
- `Loan { int Id; int BookId; int ReaderId; DateOnly LoanedOn; DateOnly DueOn; DateOnly? ReturnedOn }`
- `LoanDto { id, bookId, bookTitle, bookAuthor, readerId, readerName, loanedOn, dueOn, returnedOn, daysLate }`
- `GET /api/loans?status=open|late|returned&q=&bookId=&readerId=` (`q` procura livro ou leitor)
- `POST /api/loans` `{ bookId, readerId, dueOn }`; `POST /api/loans/{id}/return`; `POST /api/loans/{id}/undo-return`; `DELETE /api/loans/{id}` (desfaz empréstimo aberto feito hoje)
- Hoje = `TimeProvider.GetLocalNow()` convertido em `DateOnly`.
- `LoanService` (singleton) serializa as escritas com um `SemaphoreSlim`.
- `<Picker label items getLabel getDetail onPick emptyText>`; `<LendPanel open bookId? onClose>`; `<ReturnPanel open loanId? bookId? onClose>`

- [ ] **Step 1:** Testes:

```csharp
Lending_reduces_available
Cannot_lend_when_none_available          // 409 "Todos os exemplares estão emprestados."
Two_simultaneous_requests_for_last_copy_create_one_loan  // Task.WhenAll: um 200, um 409
Due_date_before_today_is_rejected        // 400
Late_only_after_due_date                 // no dia: daysLate 0; 9 dias depois: 9
Return_twice_is_rejected                 // 409
Undo_return_fails_if_copy_was_lent_again // 409
Cannot_set_copies_below_open_loans       // PUT livro -> 409
Cannot_archive_book_or_reader_with_open_loan // 409
```

- [ ] **Step 2:** FAIL → implementar (migração `Loans`) → PASS.
- [ ] **Step 3:** Testes da tela:

```tsx
it('mostra leitor só depois do livro, e prazo e botão só depois do leitor')
it('sugere prazo de hoje + 14 dias')
it('oferece "Desfazer" depois de emprestar')
```

- [ ] **Step 4:** Implementar painéis como no mockup v3. Botão desabilitado enquanto envia.
- [ ] **Step 5:** PASS; mostrar funcionando. Commit `feat: empréstimos e devoluções`.

### Task 7: Início e Empréstimos

**Files:** Create `Features/Summary/SummaryEndpoints.cs`, `SummaryTests.cs`, `pages/{Home,Loans}.tsx`, `pages/Home.test.tsx`. Modify `Readers.tsx`.

**Interfaces — Produces:** `GET /api/summary` → `{ titles, copies, available, loaned, late: LoanDto[] }`, sem contar arquivados.

- [ ] **Step 1:** Testes:

```csharp
Summary_counts_titles_copies_available_loaned_and_late
```

```tsx
it('mostra os três botões Emprestar livro, Devolver livro, Cadastrar livro')
it('mostra "Nenhum livro atrasado." sem atrasos')
it('digitar na busca leva ao Acervo já filtrado')
```

- [ ] **Step 2:** FAIL → implementar. Empréstimos: "Em aberto" (atrasados primeiro, borda vermelha) e "Já devolvidos". Leitores: ao tocar num nome, mostra o histórico.
- [ ] **Step 3:** PASS. Pedir para alguém que não participou emprestar e devolver sem explicação; anotar onde travou. Commit `feat: painel inicial e histórico`.

### Task 8: Segurança

**Files:** Create `Common/{SecurityHeaders.cs,OriginCheck.cs}`, `Features/Audit/{AuditEntry.cs,AuditService.cs,AuditEndpoints.cs}`, `SecurityTests.cs`, `AuditTests.cs`, `scripts/check-deps.ps1`, `SECURITY.md`. Modify `Program.cs`, `AuthEndpoints.cs`, `LoanService.cs`, `BookEndpoints.cs`, `ReaderEndpoints.cs`, `appsettings.Development.json`.

**Interfaces — Produces:**
- `AuditEntry { int Id; DateTimeOffset At; string User; string Action; string Detail }`; ações: `lend`, `return`, `undo-lend`, `undo-return`, `archive-book`, `archive-reader`.
- `IAuditService.Record(string action, string detail): Task`, escopo por pedido, usa o usuário logado.
- `GET /api/audit?limit=100` (mais recentes primeiro). A tela vem na Task 9.
- Configuração `AllowedOrigins` (padrão `["http://localhost:5280"]`; no Development inclui `http://localhost:5173`).

- [ ] **Step 1:** Testes:

```csharp
Five_wrong_passwords_lock_login_for_5_minutes   // 6º: 429 "Muitas tentativas. Espere 5 minutos e tente de novo."; após 5 min no Clock, entra
Responses_carry_security_headers                // CSP (default-src 'self'; frame-ancestors 'none'), X-Content-Type-Options: nosniff, Referrer-Policy: no-referrer, X-Frame-Options: DENY, em "/" e "/api/health"
Write_with_foreign_origin_is_refused            // POST com Origin: http://evil.example -> 403 "Pedido recusado."
Write_with_allowed_or_missing_origin_passes
Oversized_fields_are_rejected                   // título com 10_000 caracteres -> 400, nada gravado
Hostile_text_is_stored_and_returned_as_plain_text // título "<script>alert(1)</script>" volta idêntico
Search_with_sql_characters_returns_empty_ok     // q="'; DROP TABLE Books;--" -> 200, lista vazia, tabela intacta
Malformed_json_returns_400_in_portuguese
Unhandled_error_returns_500_without_details     // sem "Exception" nem caminho de arquivo no corpo
Lend_return_undo_and_archive_are_audited        // entradas na ordem, com usuário e livro/leitor no Detail
Audit_requires_login                            // 401
```

```tsx
it('mostra o título com <script> como texto, sem executar')
```

- [ ] **Step 2:** FAIL → implementar: bloqueio por tentativas via opções de bloqueio do Identity (5 erros, 5 minutos) usando `TimeProvider`; middleware de cabeçalhos (CSP com `style-src 'self' 'unsafe-inline'` por causa dos estilos do React, e `img-src 'self' data:`); `OriginCheck` só em POST, PUT e DELETE sob `/api`; limites de tamanho pelas regras de entrada e `MaxRequestBodySize`; tratador global de exceções; migração `Audit`.
- [ ] **Step 3:** `scripts/check-deps.ps1` roda `dotnet list package --vulnerable --include-transitive` e `npm --prefix frontend audit --omit=dev`, e falha se houver vulnerabilidade. Rodar e corrigir o que aparecer.
- [ ] **Step 4:** `SECURITY.md` em português: o que protege e como testar; o que ficou de fora de propósito (HTTPS, porque o sistema só atende `localhost`; um só perfil de usuário; cópia de segurança sem criptografia, por isso guardar o pendrive com cuidado).
- [ ] **Step 5:** `dotnet test` e testes das telas → PASS. Commit `feat: segurança`.

### Task 9: Cópia de segurança e configurações

**Files:** Create `Features/Backup/{BackupService.cs,BackupEndpoints.cs}`, `BackupTests.cs`, `pages/Settings.tsx`. Modify `Program.cs`, `Home.tsx`.

**Interfaces — Produces:**
- `GET /api/backup` → `{ folder, lastBackupOn, warning, files: string[] }`
- `PUT /api/backup/folder` `{ folder }`; `POST /api/backup`; `POST /api/backup/restore` `{ fileName }`
- Arquivos `biblioteca-yyyy-MM-dd.db`; mantém os 30 mais novos. Cópia feita com `SqliteConnection.BackupDatabase`.
- Pasta inicial: `<DataDir>\copias`.

- [ ] **Step 1:** Testes:

```csharp
Creates_one_copy_per_day
Keeps_only_30_newest
Missing_folder_sets_warning_and_app_still_starts
// warning == "Não foi possível fazer a cópia. Confira se o pendrive está conectado."
Restore_brings_back_previous_data
Restore_rejects_a_file_that_is_not_a_library_database  // 400, dados intactos
Restore_rejects_paths_outside_the_backup_folder        // "..\x.db" -> 400
```

- [ ] **Step 2:** FAIL → implementar. Copiar também antes de aplicar migrações pendentes e antes de restaurar (`antes-de-restaurar-<data-hora>.db`). Falha na cópia nunca impede o sistema de abrir.
- [ ] **Step 3:** Tela Configurações: pasta (campo de texto com exemplo `E:\Biblioteca`), "Copiar agora", lista com "Restaurar" (confirmação citando a data), trocar senha, e "Histórico de ações" (quem fez o quê e quando, vindo de `GET /api/audit`). Aviso da cópia também no Início.
- [ ] **Step 4:** PASS. Commit `feat: cópia de segurança`.

### Task 10: Programa para a escola

**Files:** Create `Common/Launcher.cs`, `LauncherTests.cs`, `Data/DemoSeed.cs`, `installer/biblioteca.iss`, `README.md`. Modify `Program.cs`, `Biblioteca.Api.csproj`.

**Interfaces — Produces:**
- `static LaunchMode Launcher.Parse(string[] args)` → `Normal | ResetPassword | Demo`
- `--redefinir-senha`: apaga o administrador e abre a tela de primeiro uso; livros e empréstimos ficam.
- `--demo`: dados inventados, só se o banco estiver vazio.

- [ ] **Step 1:** Confirmar o Windows do PC da escola (`winver`). Se for 7, parar e rever com o usuário.
- [ ] **Step 2:** Testes:

```csharp
Parse_recognizes_reset_and_demo
Reset_password_keeps_books_and_loans
Demo_seed_does_nothing_on_a_database_with_books
```

- [ ] **Step 3:** FAIL → implementar → PASS. `OutputType=WinExe` (sem janela preta); instância única por `Mutex`: a segunda só abre o navegador e sai; abrir o navegador só fora de `Development` e dos testes; erros em `<DataDir>\erros.log`. `--redefinir-senha` roda antes da checagem do `Mutex`: apaga o administrador no banco e, se já houver instância aberta, só abre o navegador; senão segue como início normal.
- [ ] **Step 4:** Gerar:

```powershell
npm --prefix frontend run build
```

```powershell
dotnet publish backend/Biblioteca.Api -c Release -r win-x64 --self-contained -o publish
```

- [ ] **Step 5:** Instalar o Inno Setup (`winget install JRSoftware.InnoSetup`). `biblioteca.iss`: atalhos "Biblioteca" (área de trabalho e menu) e "Redefinir senha" (menu); iniciar junto com o Windows; `%ProgramData%\Biblioteca` com permissão `users-modify`; desinstalar não apaga os dados.
- [ ] **Step 6:** Testar num usuário do Windows sem administrador, com internet desligada: instalar, criar administrador, cadastrar, emprestar, reiniciar o PC, conferir os dados, clicar duas vezes no atalho.
- [ ] **Step 7:** Rodar `scripts/check-deps.ps1` antes de gerar a versão final. README para o portfólio (o que é, capturas com `--demo`, como rodar, link para `SECURITY.md`). Commit `feat: instalador`.
- [ ] **Step 8:** Publicar no GitHub somente se o usuário pedir, depois de conferir que não há dados reais nem o nome da escola.
