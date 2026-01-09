@echo off
chcp 65001 >nul
echo ========================================
echo    ND VFX Tools - Git 上传脚本
echo ========================================
echo.

:: 设置工作目录为脚本所在目录
cd /d "%~dp0"

:: 检查是否已初始化 Git
if not exist ".git" (
    echo [步骤 1/5] 初始化 Git 仓库...
    git init
    git remote add origin https://github.com/ZY-ND/ND-VFX-Tools.git
    echo ✓ Git 仓库初始化完成
    echo.
) else (
    echo [步骤 1/5] Git 仓库已存在，跳过初始化
    echo.
)

:: 检查是否存在 .gitignore
if not exist ".gitignore" (
    echo [步骤 2/5] 创建 .gitignore 文件...
    (
        echo *.meta
        echo VFX Test/
        echo VFXLibraryCache.asset
        echo .DS_Store
        echo Thumbs.db
    ) > .gitignore
    echo ✓ .gitignore 创建完成
    echo.
) else (
    echo [步骤 2/5] .gitignore 已存在
    echo.
)

:: 显示当前状态
echo [步骤 3/5] 检查文件状态...
git status
echo.

:: 添加所有文件
echo [步骤 4/5] 添加文件到暂存区...
git add .
echo ✓ 文件已添加
echo.

:: 提交
echo [步骤 5/5] 提交并推送到 GitHub...
set /p commit_msg="请输入提交信息 (直接回车使用默认信息): "
if "%commit_msg%"=="" set commit_msg=更新代码

git commit -m "%commit_msg%"
echo.

:: 推送到远程仓库
echo 正在推送到 GitHub...
git push origin master:main

if errorlevel 1 (
    echo.
    echo ❌ 推送失败！可能的原因：
    echo 1. 首次推送需要设置远程分支
    echo 2. 需要先拉取远程代码
    echo.
    echo 尝试强制推送（谨慎使用）？
    choice /c YN /m "是否强制推送 (Y/N)"
    if errorlevel 2 goto :end
    if errorlevel 1 (
        git push -u origin main --force
        echo ✓ 强制推送完成
    )
) else (
    echo.
    echo ========================================
    echo ✓ 上传成功！
    echo 仓库地址: https://github.com/ZY-ND/ND-VFX-Tools
    echo ========================================
)

:end
echo.
pause
