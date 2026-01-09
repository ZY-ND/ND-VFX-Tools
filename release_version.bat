@echo off
chcp 65001 >nul
echo ========================================
echo    ND VFX Tools - 版本发布脚本
echo ========================================
echo.

:: 设置工作目录为脚本所在目录
cd /d "%~dp0"

:: 读取当前版本号
for /f "tokens=2 delims=:, " %%a in ('findstr /C:"\"version\"" package.json') do (
    set current_version=%%a
    set current_version=!current_version:"=!
)

echo 当前版本: %current_version%
echo.
echo 请选择版本更新类型：
echo [1] 主版本 (1.0.0 → 2.0.0) - 重大更新
echo [2] 次版本 (1.0.0 → 1.1.0) - 新功能
echo [3] 修订版本 (1.0.0 → 1.0.1) - Bug 修复
echo [4] 自定义版本号
echo [5] 不更新版本，直接发布
echo.

choice /c 12345 /m "请选择"
set choice_result=%errorlevel%

if %choice_result%==5 goto :skip_version

:: 解析当前版本号
for /f "tokens=1-3 delims=." %%a in ("%current_version%") do (
    set major=%%a
    set minor=%%b
    set patch=%%c
)

if %choice_result%==1 (
    set /a major+=1
    set minor=0
    set patch=0
)
if %choice_result%==2 (
    set /a minor+=1
    set patch=0
)
if %choice_result%==3 (
    set /a patch+=1
)
if %choice_result%==4 (
    set /p new_version="请输入新版本号 (格式: x.y.z): "
    goto :update_files
)

set new_version=%major%.%minor%.%patch%

:update_files
echo.
echo 新版本号: %new_version%
echo.

:: 更新 package.json
powershell -Command "(Get-Content package.json) -replace '\"version\": \".*\"', '\"version\": \"%new_version%\"' | Set-Content package.json"
echo ✓ package.json 版本已更新

:: 更新 README.md
powershell -Command "(Get-Content README.md) -replace '\*\*版本号：v.*\*\*', '**版本号：v%new_version%**' | Set-Content README.md"
echo ✓ README.md 版本已更新
echo.

:skip_version
:: 获取更新日志
echo 请输入本次更新内容 (多行输入，输入空行结束):
set update_log=
:input_loop
set /p line="> "
if "%line%"=="" goto :end_input
set update_log=%update_log%- %line%\n
goto :input_loop

:end_input
echo.
echo ========================================
echo 准备提交并推送...
echo ========================================
echo.

:: Git 操作
git add .

if "%new_version%"=="" (
    set commit_msg=更新代码
) else (
    set commit_msg=v%new_version% 版本发布
)

git commit -m "%commit_msg%"

if not "%new_version%"=="" (
    echo.
    echo 创建 Git 标签...
    git tag -a v%new_version% -m "Release v%new_version%"
    echo ✓ 标签 v%new_version% 已创建
)

echo.
echo 推送到 GitHub...
git push origin main

if not "%new_version%"=="" (
    git push origin v%new_version%
    echo ✓ 标签已推送
)

echo.
echo ========================================
echo ✓ 发布完成！
if not "%new_version%"=="" (
    echo 版本: v%new_version%
)
echo 仓库: https://github.com/ZY-ND/ND-VFX-Tools
echo ========================================
echo.
pause
