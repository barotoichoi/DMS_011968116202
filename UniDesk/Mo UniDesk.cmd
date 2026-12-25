@echo off
setlocal
cd /d "%~dp0"
if exist "UniDesk.csproj" (
    dotnet run --project UniDesk.csproj
) else (
    dotnet UniDesk.dll
)
if errorlevel 1 pause
