@echo off
cd /d "%~dp0"
set "fw=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
"%fw%\csc.exe" /nologo /target:winexe /win32icon:Midad.ico /out:Midad.exe /reference:System.Web.Extensions.dll /reference:"%fw%\WPF\WindowsBase.dll" /reference:"%fw%\WPF\PresentationCore.dll" /reference:"%fw%\WPF\PresentationFramework.dll" /reference:System.Xaml.dll Desktop.cs
