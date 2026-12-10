# Сборка Finza.exe одним файлом и установщика Finza-<версия>.msi в папку publish
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$version = ([xml](Get-Content Finza.csproj)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1

dotnet publish Finza.csproj -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -o publish
if ($LASTEXITCODE -ne 0) { exit 1 }

dotnet build installer\Finza.Installer.wixproj -c Release -p:Version=$version -p:PublishDir="$PSScriptRoot\publish" -o installer\out
if ($LASTEXITCODE -ne 0) { exit 1 }

Copy-Item "installer\out\ru-RU\Finza-$version.msi", "installer\out\Finza-$version.msi" -Destination publish -ErrorAction SilentlyContinue
Get-ChildItem publish\*.msi, publish\Finza.exe | Format-Table Name, Length
