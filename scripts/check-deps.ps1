# Falha se alguma biblioteca usada tiver vulnerabilidade conhecida. Precisa de internet.
$raiz = Split-Path $PSScriptRoot
$problema = $false

$saida = dotnet list "$raiz\Biblioteca.slnx" package --vulnerable --include-transitive --format json | Out-String
if ($LASTEXITCODE -ne 0) { Write-Host 'Não deu para conferir os pacotes do C#.'; exit 1 }
if ($saida -match '"vulnerabilities"') { Write-Host $saida; $problema = $true }

npm --prefix "$raiz\frontend" audit --omit=dev
if ($LASTEXITCODE -ne 0) { $problema = $true }

if ($problema) { Write-Host 'Há vulnerabilidades. Corrija antes de publicar.'; exit 1 }
Write-Host 'Nenhuma vulnerabilidade conhecida.'
