# Сборка одного Finza.exe в папку publish (без установки .NET на целевом ПК)
dotnet publish Finza.csproj -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -o publish
