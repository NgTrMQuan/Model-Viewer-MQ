@echo off
chcp 65001 >nul
title MK Converter - MAY TRAM (hang doi chuyen doi)
where dotnet >nul 2>&1 || (echo Chua cai .NET 8: https://dotnet.microsoft.com/download/dotnet/8.0 & pause & exit /b 1)
dotnet "%~dp0prebuilt\MKConverter.dll" --worker
