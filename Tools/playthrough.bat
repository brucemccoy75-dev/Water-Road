@echo off
rem Double-click: a bot plays the first hour and opens a report. Add -Quick for the short run.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0playthrough.ps1" %*
pause
