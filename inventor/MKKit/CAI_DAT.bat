@echo off
setlocal EnableDelayedExpansion
cd /d "%~dp0"
echo ===== Cai dat add-in MK Kit cho Autodesk Inventor =====
tasklist /FI "IMAGENAME eq Inventor.exe" | find /I "Inventor.exe" >nul && (echo [!] Hay DONG Inventor truoc khi cai. & pause & exit /b)

rem --- Tim phien ban Inventor moi nhat ---
set "YEAR="
for /d %%D in ("C:\Program Files\Autodesk\Inventor 20*") do (
  set "N=%%~nxD"
  if exist "%%D\Bin\Public Assemblies\Autodesk.Inventor.Interop.dll" set "YEAR=!N:~-4!"
)
if not defined YEAR (echo [LOI] Khong tim thay Inventor trong C:\Program Files\Autodesk. & pause & exit /b)
set "INVDIR=C:\Program Files\Autodesk\Inventor %YEAR%"
if %YEAR% GEQ 2025 (set "TF=net8.0-windows") else (set "TF=net48")
echo Inventor %YEAR%  ->  build %TF%

rem --- Can .NET SDK 8 ---
where dotnet >nul 2>nul || (echo [LOI] Chua co .NET SDK. Tai ".NET 8 SDK" x64 tai https://dotnet.microsoft.com/download roi chay lai. & pause & exit /b)
dotnet --list-sdks | findstr /B "8. 9. 10." >nul || (echo [LOI] Can .NET SDK 8 tro len. Tai tai https://dotnet.microsoft.com/download & pause & exit /b)

rem --- Build ---
dotnet build MKKit.csproj -c Release -p:TargetFramework=%TF% -p:InventorDir="%INVDIR%" -o out || (echo [LOI] Build that bai. Chup man hinh gui lai. & pause & exit /b)

rem --- Chep vao thu muc Addins cua nguoi dung ---
set "DEST=%APPDATA%\Autodesk\Inventor %YEAR%\Addins"
if not exist "%DEST%\MKKit" mkdir "%DEST%\MKKit"
copy /Y "out\MKKit.dll" "%DEST%\MKKit\" >nul
if exist "out\MKKit.deps.json" copy /Y "out\MKKit.deps.json" "%DEST%\MKKit\" >nul
powershell -NoProfile -Command "(Get-Content 'MKKit.addin.template') -replace '__DLL__', '%DEST%\MKKit\MKKit.dll' | Set-Content -Encoding UTF8 '%DEST%\MKKit.addin'"
echo.
echo [OK] Da cai MK Kit vao: %DEST%
echo Mo Inventor, mo file .ipt/.iam -> tab "MK Kit" -> nut "Xuat cho Viewer".
pause
