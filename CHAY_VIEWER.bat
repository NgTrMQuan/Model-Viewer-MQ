@echo off
chcp 65001 >nul
cd /d "%~dp0"
where node >nul 2>nul || (echo [LOI] Chua cai Node.js. Tai ban LTS tai https://nodejs.org roi chay lai. & pause & exit /b)
if not exist ".env" (
  copy ".env.example" ".env" >nul
  echo [!] Da tao file .env. Notepad se mo ra: dien APS_CLIENT_ID, APS_CLIENT_SECRET, APS_BUCKET roi LUU va DONG Notepad.
  notepad ".env"
)
if not exist "node_modules" (
  echo Dang cai thu vien lan dau, vui long cho...
  call npm install || (echo [LOI] npm install that bai. & pause & exit /b)
)
start "" http://localhost:8080
echo Dang chay MK Model Viewer. Giu cua so nay mo trong luc su dung. Dong cua so de tat.
node server.js
pause
