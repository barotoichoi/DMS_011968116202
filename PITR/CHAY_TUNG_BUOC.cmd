@echo off
setlocal
cd /d "%~dp0"
chcp 65001 >nul
set "DOTNET_NOLOGO=1"
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
if exist "%USERPROFILE%\.nuget\packages\npgsql\11.0.0\npgsql.11.0.0.nupkg" (
    dotnet restore TV4.csproj --source "%USERPROFILE%\.nuget\packages" --verbosity quiet
    if not errorlevel 1 goto startdemo
)
dotnet restore TV4.csproj
if errorlevel 1 goto fail
:startdemo
dotnet run --project TV4.csproj --no-restore -- --step
if errorlevel 1 goto fail
echo.
echo Mo thu muc KetQua va chon lan chay moi nhat de xem bao-cao.html.
pause
exit /b 0
:fail
echo.
echo Hay doc thong bao loi ben tren va xem HUONG_DAN.html.
pause
exit /b 1
