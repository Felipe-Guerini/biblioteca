# Biblioteca

Projeto pessoal: um sistema para controlar o acervo, os leitores e os empréstimos de uma biblioteca escolar. Roda no próprio computador, sem internet e sem servidor externo.

## A ideia

Saber quem pegou qual livro, quando, e se já devolveu. Pensei em quem tem pouca prática com computador: letras grandes, poucas telas, ícone sempre com texto e erros explicados em frases simples.

## O que faz

- **Acervo:** cadastrar, alterar e arquivar livros, com busca que ignora acentos.
- **Leitores:** alunos, professores e funcionários, com o histórico de cada um.
- **Empréstimos:** emprestar e devolver em poucos cliques, com "Desfazer" e aviso de atraso.
- **Contas:** um administrador; outras pessoas se cadastram e esperam a aprovação dele.
- **Cópia de segurança:** automática, em pasta ou pendrive, com restauração pela tela.
- **Histórico:** registra quem fez o quê.
- **Instalador para Windows:** não exige instalar .NET nem Node.

## Tecnologias

| Parte | Uso |
|---|---|
| Servidor | C#, ASP.NET Core (.NET 10), minimal APIs |
| Banco | SQLite com Entity Framework Core |
| Login | ASP.NET Core Identity, com cookie |
| Telas | React 19, TypeScript, Vite |
| Testes | xUnit (servidor) e Vitest com Testing Library (telas) |
| Instalador | Inno Setup 6 |

## Como rodar

Precisa do Windows, do [.NET 10 SDK](https://dotnet.microsoft.com/download) e do [Node.js 24](https://nodejs.org).

Baixe o código:

```powershell
git clone https://github.com/Felipe-Guerini/biblioteca.git
```

```powershell
cd biblioteca
```

Instale as bibliotecas e monte as telas:

```powershell
npm --prefix frontend install
```

```powershell
npm --prefix frontend run build
```

Inicie o sistema:

```powershell
dotnet run --project backend/Biblioteca.Api
```

Abra http://localhost:5280. No primeiro acesso, crie o administrador. Para parar, aperte `Ctrl+C`.

Para experimentar com livros e leitores inventados, num banco separado:

```powershell
dotnet run --project backend/Biblioteca.Api -- --demo --DataDir "$env:TEMP\biblioteca-demo"
```

## Testes

```powershell
dotnet test
```

```powershell
npm --prefix frontend test -- --run
```

## Gerar o instalador

Precisa do [Inno Setup 6](https://jrsoftware.org/isinfo.php). Primeiro, confira se há bibliotecas com falha conhecida:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\check-deps.ps1
```

```powershell
npm --prefix frontend run build
```

```powershell
dotnet publish backend/Biblioteca.Api -c Release -r win-x64 --self-contained -o publish
```

```powershell
& "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" installer\biblioteca.iss
```

O arquivo sai em `installer\Output`. Ele não tem assinatura digital, então o Windows mostra um aviso ao instalar.

## Como está organizado

```
backend/Biblioteca.Api     servidor, separado por assunto em Features/
backend/Biblioteca.Tests   testes do servidor
frontend/src               telas
installer/                 instalador
docs/                      planejamento e protótipos
```

## Segurança e dados

O sistema só responde no próprio computador. As proteções e o que ficou de fora de propósito estão em [SECURITY.md](SECURITY.md).

Os dados ficam em `%ProgramData%\Biblioteca` (banco, configurações, cópias e `erros.log`). Desinstalar não apaga.
