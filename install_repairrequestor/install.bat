@echo off
setlocal EnableExtensions
chcp 65001 >nul

rem ============================================================
rem  Установка RepairRequestor в %LOCALAPPDATA%\repair_requestor
rem  Запускается из самораспаковывающегося архива (WinRAR SFX)
rem  или вручную из папки install_repairrequestor.
rem ============================================================

set "SRC=%~dp0"
if "%SRC:~-1%"=="\" set "SRC=%SRC:~0,-1%"
set "TARGET=%LOCALAPPDATA%\repair_requestor"
set "APP=%TARGET%\bin\Release\RepairRequestor.exe"
set "DB_BAT=%TARGET%\SQL\launch_db.bat"

if not exist "%SRC%\bin\Release\RepairRequestor.exe" (
    echo [ERROR] В архиве нет bin\Release\RepairRequestor.exe
    echo         Распакуйте архив полностью, не меняя структуру папок.
    pause
    exit /b 1
)

echo.
echo  Установка RepairRequestor
echo  Папка: %TARGET%
echo.

if not exist "%TARGET%" mkdir "%TARGET%" >nul 2>&1
if not exist "%TARGET%" (
    echo [ERROR] Не удалось создать папку установки.
    pause
    exit /b 1
)

rem Копируем программу и скрипты, кроме файла базы.
robocopy "%SRC%" "%TARGET%" /E /XF repair.db /NFL /NDL /NJH /NJS /NP /R:2 /W:1 >nul
if errorlevel 8 (
    echo [ERROR] Не удалось скопировать файлы.
    pause
    exit /b 1
)

rem База создаётся пустой: структура и справочники, без пользователей и заявок.
if not exist "%TARGET%\db" mkdir "%TARGET%\db" >nul 2>&1
if exist "%TARGET%\db\repair.db" (
    echo [INFO] Существующая база сохранена: %TARGET%\db\repair.db
) else (
    echo Создаю пустую базу данных...
    call "%TARGET%\SQL\create_db.bat"
    if errorlevel 1 (
        echo [WARN] Не удалось создать базу. Запустите SQL\launch_db.bat
    ) else (
        echo [OK] База данных создана.
    )
)

rem Два ярлыка на рабочем столе.
powershell -NoProfile -ExecutionPolicy Bypass -File "%SRC%\make_shortcuts.ps1" -Target "%TARGET%"
if errorlevel 1 (
    echo [WARN] Не удалось создать ярлыки на рабочем столе.
    echo        Запустите вручную: make_shortcuts.ps1 -Target "%TARGET%"
) else (
    echo [OK] Ярлыки созданы на рабочем столе.
)

echo.
echo [OK] Установка завершена.
start "" "%APP%"
endlocal
