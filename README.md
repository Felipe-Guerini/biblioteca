# Biblioteca escolar

Sistema local para controlar acervo, leitores e empréstimos, pensado para quem tem pouca prática com computador: letras grandes, poucas telas e ícone sempre com texto. Funciona sem internet.

## O que faz

- Acervo com busca que ignora acentos, e um livrinho por exemplar.
- Leitores (aluno, professor, funcionário) e o histórico de cada um.
- Emprestar e devolver em poucos toques, com "Desfazer".
- Tela inicial com totais e atrasados.
- Cópia de segurança diária e restauração.
- Histórico de ações e proteções descritas em [SECURITY.md](SECURITY.md).

**Tecnologia:** ASP.NET Core (.NET 10), EF Core + SQLite, React + TypeScript, Inno Setup.

## Rodar pelo código

Precisa do .NET 10 SDK e do Node 24.

```powershell
npm --prefix frontend install
```

```powershell
npm --prefix frontend run build
```

```powershell
dotnet run --project backend/Biblioteca.Api
```

Abra http://localhost:5280. Para ver com dados inventados (só num banco vazio):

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

Precisa do Inno Setup 6.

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

O arquivo sai em `installer\Output`.

## Onde ficam os dados

`%ProgramData%\Biblioteca`: banco, configurações, cópias e `erros.log`. Desinstalar não apaga.
