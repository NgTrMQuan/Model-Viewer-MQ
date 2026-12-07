@echo off
cd /d "%~dp0"
echo ===== Cai MK Kit (ban build san cho Inventor 2025+) =====
tasklist /FI "IMAGENAME eq Inventor.exe" | find /I "Inventor.exe" >nul && (echo [!] Hay DONG Inventor truoc khi cai. & pause & exit /b)
set "YEAR="
for /d %%D in ("C:\Program Files\Autodesk\Inventor 20*") do set "YEAR=%%~nxD"
set "YEAR=%YEAR:~-4%"
if "%YEAR%"=="" (echo [LOI] Khong tim thay Inventor. & pause & exit /b)
set "DEST=%APPDATA%\Autodesk\Inventor %YEAR%\Addins"
if not exist "%DEST%\MKKit" mkdir "%DEST%\MKKit"
copy /Y "prebuilt\MKKit.dll" "%DEST%\MKKit\" >nul || (echo [LOI] Khong chep duoc MKKit.dll. & pause & exit /b)
copy /Y "prebuilt\MKKit.deps.json" "%DEST%\MKKit\" >nul
copy /Y "prebuilt\MKKit.runtimeconfig.json" "%DEST%\MKKit\" >nul
powershell -NoProfile -Command "(Get-Content 'MKKit.addin.template') -replace '__DLL__', '%DEST%\MKKit\MKKit.dll' | Set-Content -Encoding UTF8 '%DEST%\MKKit.addin'"
echo [OK] Da cai MK Kit cho Inventor %YEAR% tai: %DEST%
pause
