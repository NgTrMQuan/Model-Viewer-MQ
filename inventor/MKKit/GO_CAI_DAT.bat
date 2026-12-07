@echo off
setlocal EnableDelayedExpansion
for /d %%D in ("%APPDATA%\Autodesk\Inventor 20*") do (
  if exist "%%D\Addins\MKKit.addin" (del /Q "%%D\Addins\MKKit.addin" & rmdir /S /Q "%%D\Addins\MKKit" & echo Da go MK Kit khoi %%D)
)
pause
