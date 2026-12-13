@echo off
chcp 936 >nul
set "OUTDIR=%~dp0Release"
set "BASE=%~dp0."
set "TEMPDIR=%~dp0exe_temp"

echo ========================================
echo  GameOfMir C# 一键编译工具
echo ========================================
echo.

rem 安全校验：确保所有路径非空且不是根目录
if not defined OUTDIR (echo 错误：OUTDIR 未设置！ & pause & exit /b 1)
if "%OUTDIR%"=="" (echo 错误：OUTDIR 为空！ & pause & exit /b 1)
if /i "%OUTDIR%"=="E:\" (echo 错误：OUTDIR 不能是盘符根目录！ & pause & exit /b 1)
if /i "%OUTDIR%"=="E:/" (echo 错误：OUTDIR 不能是盘符根目录！ & pause & exit /b 1)
if /i "%OUTDIR%"=="C:\" (echo 错误：OUTDIR 不能是盘符根目录！ & pause & exit /b 1)
if /i "%OUTDIR%"=="C:/" (echo 错误：OUTDIR 不能是盘符根目录！ & pause & exit /b 1)

if not defined TEMPDIR (echo 错误：TEMPDIR 未设置！ & pause & exit /b 1)
if "%TEMPDIR%"=="" (echo 错误：TEMPDIR 为空！ & pause & exit /b 1)
if /i "%TEMPDIR%"=="E:\" (echo 错误：TEMPDIR 不能是盘符根目录！ & pause & exit /b 1)
if /i "%TEMPDIR%"=="E:/" (echo 错误：TEMPDIR 不能是盘符根目录！ & pause & exit /b 1)
if /i "%TEMPDIR%"=="C:\" (echo 错误：TEMPDIR 不能是盘符根目录！ & pause & exit /b 1)
if /i "%TEMPDIR%"=="C:/" (echo 错误：TEMPDIR 不能是盘符根目录！ & pause & exit /b 1)

echo 清空旧文件...
if exist "%OUTDIR%" rd /s /q "%OUTDIR%"
mkdir "%OUTDIR%"

if "%1"=="" goto all
if /i "%1"=="mapedit" goto mapedit
if /i "%1"=="dataedit" goto dataedit
if /i "%1"=="dbsrv" goto dbsrv
if /i "%1"=="loginsrv" goto loginsrv
if /i "%1"=="m2server" goto m2server
if /i "%1"=="selgate" goto selgate
if /i "%1"=="logingate" goto logingate
if /i "%1"=="rungate" goto rungate
if /i "%1"=="logdatasrv" goto logdatasrv
if /i "%1"=="mirconsole" goto mirconsole
goto all

:mapedit
if not exist "%BASE%\tools\MapEdit" (echo [跳过] tools\MapEdit 不存在 & goto :eof)
echo 编译 MapEdit...
cd /d "%BASE%\tools\MapEdit"
dotnet publish -c Release -r win-x86 --self-contained false /p:PublishSingleFile=true /p:DebugType=none /p:DebugSymbols=false -o "%OUTDIR%\temp"
copy /y "%OUTDIR%\temp\MapEdit.exe" "%OUTDIR%\MapEdit.exe" >nul
rd /s /q "%OUTDIR%\temp"
echo 完成！
goto :eof

:dataedit
if not exist "%BASE%\tools\DataEdit" (echo [跳过] tools\DataEdit 不存在 & goto :eof)
echo 编译 DataEdit...
cd /d "%BASE%\tools\DataEdit"
dotnet publish -c Release -r win-x86 --self-contained false /p:PublishSingleFile=true /p:DebugType=none /p:DebugSymbols=false -o "%OUTDIR%\temp"
copy /y "%OUTDIR%\temp\DataEdit.exe" "%OUTDIR%\DataEdit.exe" >nul
rd /s /q "%OUTDIR%\temp"
echo 完成！
goto :eof

:dbsrv
echo 编译 DBServer...
cd /d "%BASE%\DBsrv200"
dotnet publish -c Release -r win-x86 --self-contained false /p:PublishSingleFile=true /p:DebugType=none /p:DebugSymbols=false -o "%OUTDIR%\temp"
copy /y "%OUTDIR%\temp\DBServer.exe" "%OUTDIR%\DBServer.exe" >nul
rd /s /q "%OUTDIR%\temp"
echo 完成！
goto :eof

:loginsrv
echo 编译 LoginSrv...
cd /d "%BASE%\Logsrv"
dotnet publish -c Release -r win-x86 --self-contained false /p:PublishSingleFile=true /p:DebugType=none /p:DebugSymbols=false -o "%OUTDIR%\temp"
rem Logsrv.csproj 的 AssemblyName 已改成 LoginSrv，产物文件名直接就是 LoginSrv.exe。
rem 不能用 Logsrv.exe 再改名：单文件 exe 改名后 host 会去磁盘找 Logsrv.dll，报 does not exist 直接起不来。
copy /y "%OUTDIR%\temp\LoginSrv.exe" "%OUTDIR%\LoginSrv.exe" >nul
if not exist "%OUTDIR%\LoginSrv.exe" echo [错误] LoginSrv.exe 未生成：请确认 Logsrv 工程 AssemblyName=LoginSrv
rd /s /q "%OUTDIR%\temp"
echo 完成！
goto :eof

:m2server
echo 编译 M2Server...
cd /d "%BASE%\Mir200"
dotnet publish -c Release -r win-x86 --self-contained false /p:PublishSingleFile=true /p:DebugType=none /p:DebugSymbols=false -o "%OUTDIR%\temp"
copy /y "%OUTDIR%\temp\M2Server.exe" "%OUTDIR%\M2Server.exe" >nul
rd /s /q "%OUTDIR%\temp"
echo 完成！
goto :eof

:selgate
echo 编译 SelGate...
cd /d "%BASE%\SelGate"
dotnet publish -c Release -r win-x86 --self-contained false /p:PublishSingleFile=true /p:DebugType=none /p:DebugSymbols=false -o "%OUTDIR%\temp"
copy /y "%OUTDIR%\temp\SelGate.exe" "%OUTDIR%\SelGate.exe" >nul
rd /s /q "%OUTDIR%\temp"
echo 完成！
goto :eof

:logingate
echo 编译 LoginGate...
cd /d "%BASE%\LoginGate"
dotnet publish -c Release -r win-x86 --self-contained false /p:PublishSingleFile=true /p:DebugType=none /p:DebugSymbols=false -o "%OUTDIR%\temp"
copy /y "%OUTDIR%\temp\LoginGate.exe" "%OUTDIR%\LoginGate.exe" >nul
rd /s /q "%OUTDIR%\temp"
echo 完成！
goto :eof

:rungate
echo 编译 RunGate...
cd /d "%BASE%\RunGate"
dotnet publish -c Release -r win-x86 --self-contained false /p:PublishSingleFile=true /p:DebugType=none /p:DebugSymbols=false -o "%OUTDIR%\temp"
copy /y "%OUTDIR%\temp\RunGate.exe" "%OUTDIR%\RunGate.exe" >nul
rd /s /q "%OUTDIR%\temp"
echo 完成！
goto :eof

:logdatasrv
echo 编译 LogDataServer...
cd /d "%BASE%\LogDataSrv"
dotnet publish -c Release -r win-x86 --self-contained false /p:PublishSingleFile=true /p:DebugType=none /p:DebugSymbols=false -o "%OUTDIR%\temp"
copy /y "%OUTDIR%\temp\LogDataServer.exe" "%OUTDIR%\LogDataServer.exe" >nul
rd /s /q "%OUTDIR%\temp"
echo 完成！
goto :eof

:mirconsole
echo 编译 MirConsole...
cd /d "%BASE%\MirConsole"
dotnet publish -c Release -r win-x86 --self-contained false /p:PublishSingleFile=true /p:DebugType=none /p:DebugSymbols=false -o "%OUTDIR%\temp"
copy /y "%OUTDIR%\temp\MirConsole.exe" "%OUTDIR%\MirConsole.exe" >nul
rd /s /q "%OUTDIR%\temp"
echo 完成！
goto :eof

:all
echo 开始编译全部...
call :mapedit
if not exist "%BASE%\tools\MapEdit" (echo [跳过] tools\MapEdit 不存在 & goto :eof)
call :dataedit
if not exist "%BASE%\tools\DataEdit" (echo [跳过] tools\DataEdit 不存在 & goto :eof)
call :dbsrv
call :loginsrv
call :m2server
call :selgate
call :logingate
call :rungate
call :logdatasrv
call :mirconsole

rem 终极清理：把 exe 移到临时位置，删整个 Release 目录，再把 exe 放回来
echo 终极清理...
if exist "%TEMPDIR%" rd /s /q "%TEMPDIR%"
mkdir "%TEMPDIR%"
copy /y "%OUTDIR%\*.exe" "%TEMPDIR%\" >nul
rd /s /q "%OUTDIR%"
mkdir "%OUTDIR%"
copy /y "%TEMPDIR%\*.exe" "%OUTDIR%\" >nul
rd /s /q "%TEMPDIR%"

goto end

:end
echo.
echo ========================================
echo  编译完成！输出目录：%OUTDIR%
echo ========================================
echo.
dir "%OUTDIR%\*.exe" /b
echo.
pause