# Segurança

O sistema roda num único computador e só atende `localhost`. Nenhum sistema é totalmente seguro; abaixo, o que foi protegido, como conferir e o que ficou de fora.

## O que está protegido

| Risco | Proteção | Teste |
|---|---|---|
| Acesso pela rede ou internet | Só escuta `127.0.0.1` e `::1`; recusa outro nome de endereço | `netstat -ano \| findstr 5280` |
| Entrar sem senha | Toda a API exige login, menos entrada e verificação de saúde | `SecurityTests`, `AuthTests`, `BackupTests` |
| Adivinhar a senha | 5 erros bloqueiam por 5 minutos, inclusive tentativas simultâneas | `SecurityTests` |
| Senha roubada do banco | Guardada só como hash (ASP.NET Core Identity) | |
| Sessão | Cookie `HttpOnly` e `SameSite=Strict`; trocar a senha derruba as outras sessões | `SecurityTests` |
| Outro site gravando dados pelo navegador | Confere a origem e só aceita JSON | `SecurityTests` |
| Código malicioso em título ou nome | O React mostra como texto; CSP só carrega o que é do próprio programa, sem nada embutido | `Books.test.tsx`, `SecurityTests` |
| Outro site dividindo janela ou lendo arquivos daqui | Cabeçalhos `Cross-Origin-*` em `same-origin`; câmera, microfone e localização desligados | `SecurityTests` |
| Injeção de SQL | Consultas parametrizadas (Entity Framework) | `SecurityTests` |
| Pedidos enormes ou em excesso | Corpo até 100 KB, até 100 conexões, limites de tamanho nos campos | `SecurityTests` |
| Detalhes técnicos vazando | Erros viram frase simples; o detalhe vai para `erros.log` | `SecurityTests` |
| Cópia de segurança adulterada | Restaurar só aceita cópia íntegra deste sistema, sem comandos escondidos no banco, e só da pasta escolhida | `BackupTests` |
| Restaurar e perder contas | A restauração troca só os dados da biblioteca; contas e senhas continuam as de hoje | `HardeningTests` |
| Computador deixado aberto | A sessão vence em 1 hora sem uso, e "Sair" invalida o acesso | `HardeningTests` |
| Nome que se passa por outro | No cadastro, só letras, números, espaço, ponto e hífen | `HardeningTests` |
| Programa trocado por um falso | Instalado em `Arquivos de Programas`, onde só o administrador do Windows grava | |
| Bibliotecas com falha conhecida | `scripts/check-deps.ps1` antes de cada versão | |

## O que ficou de fora de propósito

- **HTTPS:** o tráfego não sai do computador.
- **Só dois níveis de acesso:** um administrador e os demais, sem outros perfis.
- **Banco e cópias sem criptografia:** quem usa o computador ou pega o pendrive consegue ler. Guarde o pendrive com cuidado.
- **Qualquer usuário do Windows nesse PC** pode ler e alterar `%ProgramData%\Biblioteca` (é o que permite usar sem administrador).
- **"Redefinir senha"** não pede a senha antiga: apaga todas as contas, e quem está no computador pode criar um novo administrador. Os dados ficam.
- **"Cadastre-se"** é aberto a quem está no computador, mas a conta só entra depois que o único administrador aprovar (no máximo 10 esperando). Só o administrador aprova e remove contas, muda a pasta das cópias e restaura.
- **Instalador sem assinatura digital:** o Windows mostra um aviso ao instalar. Use só o arquivo gerado por você.
- **Vírus no próprio computador:** o sistema não protege contra um PC já infectado. Mantenha antivírus e Windows atualizados. O Windows 10 encerrou o suporte normal em outubro de 2025.
- **Ataque de negação de serviço (DDoS):** pela rede não é possível, pois o sistema não é alcançável de fora. Um programa no próprio PC ainda poderia atrapalhar ou bloquear o login por 5 minutos.
