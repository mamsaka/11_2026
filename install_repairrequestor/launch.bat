@echo off
setlocal
chcp 65001 >nul

rem Портативный запуск из текущей папки (без установки в AppData).

set "ROOT=%~dp0"
if "%ROOT:~-1%"=="\" set "ROOT=%ROOT:~0,-1%"

if not exist "%ROOT%\bin\Release\RepairRequestor.exe" (
    echo [ERROR] Не найден файл приложения:
    echo         %ROOT%\bin\Release\RepairRequestor.exe
    pause
    exit /b 1
)

if not exist "%ROOT%\db\repair.db" (
    echo База данных не найдена, создаю...
    call "%ROOT%\SQL\create_db.bat"
)

start "" "%ROOT%\bin\Release\RepairRequestor.exe"
endlocal
