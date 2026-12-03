@echo off
setlocal
chcp 65001 >nul
pushd "%~dp0"

if not exist "..\db\repair.db" (
    echo База данных не найдена, создаю из init_db.sql...
    call "%~dp0create_db.bat"
    if errorlevel 1 (
        echo [ERROR] Не удалось создать базу. Смотрите SQL\logs\log.txt
        pause
        popd & endlocal & exit /b 1
    )
) else (
    echo База данных уже существует:
    echo   %~dp0..\db\repair.db
    echo.
    echo Чтобы пересоздать базу с нуля, запустите SQL\create_db.bat
    echo ВНИМАНИЕ: пересоздание удалит текущие заявки.
)

echo.
echo Открываю папку с базой...
start "" explorer "%~dp0..\db"
popd
endlocal
