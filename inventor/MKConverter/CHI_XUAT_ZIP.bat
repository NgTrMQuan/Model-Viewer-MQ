@echo off
chcp 65001 >nul
dotnet "%~dp0prebuilt\MKConverter.dll" --no-upload %*
