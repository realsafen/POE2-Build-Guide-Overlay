@echo off
rem Builds "Build Guide.exe" from this folder with the C# compiler that is part of Windows (.NET Framework 4).
rem First the builds in builds\*.json are packed into data\build-*.gz, so a change there gets into the program.
setlocal enabledelayedexpansion
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
  echo The .NET Framework 4 compiler wasn't found on this PC.
  pause
  exit /b 1
)
powershell -NoProfile -ExecutionPolicy Bypass -Command "$here = (Get-Location).ProviderPath; Get-ChildItem builds\*.json | ForEach-Object { $in = [IO.File]::ReadAllBytes($_.FullName); $out = New-Object IO.MemoryStream; $zip = New-Object IO.Compression.GZipStream($out, [IO.Compression.CompressionMode]::Compress); $zip.Write($in, 0, $in.Length); $zip.Close(); [IO.File]::WriteAllBytes((Join-Path $here ('data\build-' + $_.BaseName + '.gz')), $out.ToArray()) }"
if errorlevel 1 echo The builds could not be packed again. The program gets them as they were.
set RES=/resource:src\icon.ico,icon.ico
for %%f in (data\*.gz) do set RES=!RES! /resource:%%f,%%~nxf
if exist data\art.bin set RES=!RES! /resource:data\art.bin,art.bin
"%CSC%" /nologo /codepage:65001 /unsafe /optimize+ /target:winexe /out:"Build Guide.exe" /win32icon:src\icon.ico %RES% /reference:System.dll,System.Core.dll,System.Xml.dll,System.Drawing.dll,System.Windows.Forms.dll src\*.cs
if errorlevel 1 (echo Something went wrong. The lines above say what.) else (echo Done: "Build Guide.exe")
pause
