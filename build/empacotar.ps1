# Gera dist\ComunicacaoChecker.zip a partir da pasta Aplicativo, pronto para anexar a uma Release do GitHub.
# Inclui apenas o que o usuário precisa: o executável, o cadastro integracoes.json e a pasta Licencas.
# Ficam de fora o histórico local (Dados) e documentos internos.
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$source = Join-Path $projectRoot 'Aplicativo'
$dist = Join-Path $projectRoot 'dist'
$staging = Join-Path $dist 'ComunicacaoChecker'
$zip = Join-Path $dist 'ComunicacaoChecker.zip'

if (-not (Test-Path -LiteralPath (Join-Path $source 'ComunicacaoChecker.exe'))) {
    throw 'Aplicativo\ComunicacaoChecker.exe não encontrado. Rode build\compilar.ps1 primeiro.'
}

if (Test-Path -LiteralPath $dist) { Remove-Item -LiteralPath $dist -Recurse -Force }
New-Item -ItemType Directory -Path $staging -Force | Out-Null
foreach ($item in 'ComunicacaoChecker.exe', 'integracoes.json', 'Licencas') {
    $path = Join-Path $source $item
    if (Test-Path -LiteralPath $path) { Copy-Item -LiteralPath $path -Destination $staging -Recurse }
}

Compress-Archive -Path $staging -DestinationPath $zip -CompressionLevel Optimal
Remove-Item -LiteralPath $staging -Recurse -Force
Write-Output "Pacote gerado: $zip"
