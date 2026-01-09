# ND VFX Tools
**版本号：v1.0.0**

## 📦 简介
Unity 特效制作工具集，提供高效的特效预览和组合功能。

## ✨ 核心功能

### 1. VFX Composer（特效组合器）
- 🎨 实时预览多个粒子特效
- 🔄 支持播放/暂停/重播控制
- 📐 3D 场景视角实时查看
- 💾 一键生成组合预制体

### 2. Library Browser（预制体浏览器）
- 📂 可视化浏览项目中的预制体
- 🔍 支持搜索和筛选
- 👁️ 实时预览预制体内容
- ➕ 快速添加到 Composer

## 🚀 安装方法

### 通过 Git URL 安装（推荐）

1. 打开 Unity 编辑器
2. 打开 `Window > Package Manager`
3. 点击左上角 `+` 按钮
4. 选择 `Add package from git URL...`
5. 输入：`https://github.com/ZY-ND/ND-VFX-Tools.git`
6. 点击 `Add`

### 通过本地路径安装

1. 将整个 `VFX Tools` 文件夹复制到目标项目的 `Packages/` 目录下
2. 重命名为 `com.nd.vfxtools`
3. Unity 会自动识别并加载

### 通过 manifest.json 安装

在项目的 `Packages/manifest.json` 中添加：

```json
{
  "dependencies": {
    "com.nd.vfxtools": "https://github.com/ZY-ND/ND-VFX-Tools.git",
    ...其他依赖
  }
}
```

或本地路径：
```json
{
  "dependencies": {
    "com.nd.vfxtools": "file:../本地路径/com.nd.vfxtools",
    ...其他依赖
  }
}
```

## 📖 使用说明

### 打开工具窗口
- 菜单栏：`Tools > VFX Composer`

### VFX Composer 使用流程
1. 点击 `Open Library Browser` 打开预制体浏览器
2. 在浏览器中选择特效预制体，点击 `Add to Composer`
3. 在 Composer 列表中查看和调整特效
4. 使用播放控制按钮实时预览效果
5. 点击 `Create Combined Prefab` 生成组合预制体

### 快捷操作
- **播放/暂停**：控制所有特效的播放状态
- **重播**：重新播放所有特效
- **删除**：从列表中移除选中的特效
- **清空列表**：移除所有特效

## ⚙️ 系统要求
- Unity 2021.3 或更高版本
- 支持粒子系统（Particle System）

## 🔧 技术特性
- ✅ 基于 EditorPrefs 的配置持久化
- ✅ Editor 模式下的粒子系统实时模拟
- ✅ SceneView 自动重绘机制
- ✅ 无需进入 Play 模式即可预览

## 📝 更新日志

### v1.0.0 (2026-01-09)
- 🎉 初始版本发布
- ✨ VFX Composer 核心功能
- ✨ Library Browser 浏览器
- ✨ 实时预览系统
- ✨ 预制体组合生成

## 📄 许可证
[在此添加你的许可证信息]

## 👤 作者
ND

## 🔗 相关链接
- Git 仓库：https://github.com/ZY-ND/ND-VFX-Tools
- 问题反馈：https://github.com/ZY-ND/ND-VFX-Tools/issues

---
**注意**：本工具为编辑器工具，仅在 Unity Editor 环境下运行。
