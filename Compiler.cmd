@echo off
setlocal
cd /d "%~dp0"
set "DOTNET_CLI_HOME=%~dp0.dotnet-home"
set "NUGET_PACKAGES=%~dp0.nuget\packages"
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
set "MPAD_DOTNET=dotnet"
if exist "%~dp0.dotnet\dotnet.exe" set "MPAD_DOTNET=%~dp0.dotnet\dotnet.exe"

"%MPAD_DOTNET%" --list-sdks 2>nul | findstr /b /c:"10." >nul
if errorlevel 1 (
    echo Le SDK .NET 10 x64 est requis pour compiler. Le runtime seul ne suffit pas.
    echo Installer le SDK depuis https://dotnet.microsoft.com/download/dotnet/10.0
    echo Puis fermer et rouvrir le terminal.
    set "MPAD_RESULT=1"
    goto :finish
)

"%MPAD_DOTNET%" publish "Windows\MPAD.csproj" -c Release -r win-x64 --self-contained true -o "dist\win-x64"
set "MPAD_RESULT=%ERRORLEVEL%"
if not "%MPAD_RESULT%"=="0" goto :finish
echo.
echo Compilation terminee : "%~dp0dist\win-x64\MPAD.exe"
echo Pour deplacer le logiciel, copier tout le dossier dist\win-x64.

:finish
if /i not "%~1"=="/nopause" pause
exit /b %MPAD_RESULT%
