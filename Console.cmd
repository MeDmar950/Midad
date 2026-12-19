@echo off
chcp 65001 >nul
cd /d "%~dp0"
if "%~1"=="" (
    runtime\python.exe -B -X utf8 compiler.py
) else (
    runtime\python.exe -B -X utf8 compiler.py "%~1"
)
pause

