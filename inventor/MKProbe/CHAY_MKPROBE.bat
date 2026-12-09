@echo off
chcp 65001 >nul
title MKProbe - thu phan giai mo hinh Inventor
where dotnet >nul 2>&1 || (echo Chua cai .NET 8. Tai tai https://dotnet.microsoft.com/download/dotnet/8.0 ^(".NET Desktop Runtime 8"^) & pause & exit /b 1)
dotnet "%~dp0prebuilt\MKProbe.dll" %*
