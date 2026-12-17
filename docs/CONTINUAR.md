# Onde paramos (17/12/2026)

## Ler primeiro
- Documento: `docs/superpowers/specs/2026-12-07-biblioteca-design.md`
- Plano (10 etapas): `docs/superpowers/plans/2026-12-07-biblioteca.md`
- Visual aprovado: `docs/design/mockup-v3.html`

## Situação
- Etapas 1 (base), 2 (login na API), 3 (layout e login) e 4 (acervo) prontas, no ramo `desenvolvimento`.
- Testes: 29 no C# (`dotnet test`) e 10 nas telas (`npm --prefix frontend test -- --run`).
- Próxima: **etapa 5, leitores**.
- O usuário rodou o sistema e conseguiu entrar. O banco dele está em `C:\ProgramData\Biblioteca`: não apagar.

## Como trabalhar
- Uma etapa por vez, só depois do "sim" do usuário, que está aprendendo (estudo e portfólio).
- Explicar em poucas linhas, mostrar funcionando e salvar no Git ao final. Rodar os dois conjuntos de testes **antes** do commit.

## O que aprendemos
- Pacotes NuGet: fixar `--version "10.*"`; sem isso vêm os do .NET 11, incompatíveis.
- `npm create vite` ignorou `--template react-ts`; o React foi configurado à mão.
- Nos testes, `UseWebRoot` não vale: a troca das telas está em `ApiFactory.cs` (`StaticFileOptions`).
- Para testar no navegador, usar `--DataDir` numa pasta temporária, para não mexer no banco do usuário.
- Desligar o `dotnet run` antes de compilar (o arquivo fica travado).

## Pendente com a escola
Versão do Windows, permissão para instalar, destino da cópia de segurança, prazo e limite de livros por pessoa, quantas pessoas usam o sistema, autorização para citar o nome.
