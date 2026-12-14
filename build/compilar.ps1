param(
    [string] $Sdk = 'dotnet',
    [ValidateSet('win-x64','win-arm64','win-x86')]
    [string] $Runtime = 'win-x64'
)

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $projectRoot 'src\ComunicacaoChecker.csproj'
$destination = Join-Path $projectRoot 'Aplicativo'
$catalogFile = Join-Path $destination 'integracoes.json'
$existingCatalog = if (Test-Path -LiteralPath $catalogFile) { [IO.File]::ReadAllBytes($catalogFile) }

try {
    $publish = @('publish', $project, '-c', 'Release', '-r', $Runtime, '--self-contained', 'true',
        '-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=false',
        '-p:EnableCompressionInSingleFile=true', '-p:DebugType=None', '-o', $destination)
    & $Sdk @publish
    if ($LASTEXITCODE -ne 0) { throw 'Falha no dotnet publish.' }
    # Sem extração para o %TEMP% (modo portátil): o runtime de desktop traz 5 DLLs nativas do WPF que o WinForms não usa.
    # Removê-las deixa só o .exe e o cadastro (testado: --validar 11/11 e navegação completa sem elas).
    foreach ($native in 'D3DCompiler_47_cor3.dll', 'PenImc_cor3.dll', 'PresentationNative_cor3.dll', 'vcruntime140_cor3.dll', 'wpfgfx_cor3.dll') {
        $file = Join-Path $destination $native
        if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file -Force }
    }
}
finally {
    if ($null -ne $existingCatalog) { [IO.File]::WriteAllBytes($catalogFile, [byte[]]$existingCatalog) }
}

$assets = Get-Content -LiteralPath (Join-Path $projectRoot 'src\obj\project.assets.json') -Raw | ConvertFrom-Json
$licenses = Join-Path $destination 'Licencas'
New-Item -ItemType Directory -Path $licenses -Force | Out-Null
foreach ($dependency in $assets.project.frameworks.PSObject.Properties.Value.downloadDependencies) {
    if ($dependency.name -notmatch '^(Microsoft\.NETCore\.App|Microsoft\.WindowsDesktop\.App)\.Runtime\.') { continue }
    $version = ($dependency.version.Trim('[',']') -split ',')[0].Trim()
    foreach ($packageRoot in $assets.packageFolders.PSObject.Properties.Name) {
        $packagePath = Join-Path $packageRoot "$($dependency.name.ToLowerInvariant())\$version"
        foreach ($file in 'LICENSE', 'LICENSE.TXT', 'THIRD-PARTY-NOTICES.TXT') {
            $source = Join-Path $packagePath $file
            if (Test-Path -LiteralPath $source) { Copy-Item -LiteralPath $source -Destination (Join-Path $licenses "$($dependency.name)-$file") }
        }
    }
}

Write-Output "Executavel e cadastro em $destination"
