@echo off
chcp 65001 >nul
title MK Converter - MAY TRAM (chat luong rat cao)
dotnet "%~dp0prebuilt\MKConverter.dll" --worker --quality=ultra
