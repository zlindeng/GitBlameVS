# Git Blame for Visual Studio

[English](README.md) | [简体中文](README.zh-CN.md)

在 Visual Studio 编辑器中，光标所在行会自动显示 Git blame 信息。无需切换窗口，即可查看这一行代码的修改者、修改时间和提交原因。

![preview](assets/preview.gif)

## 功能特性

- **行内 blame 提示**：光标所在行的行尾显示作者、时间和提交说明。
- **悬停查看完整信息**：鼠标悬停在 blame 文本上，可查看完整 commit hash、作者、精确时间和完整提交说明。如果 blame 文本正好出现在光标下方，需要把光标移开再重新悬停才会展开。

## 环境要求

- Visual Studio 2022 或更高版本（Community / Professional / Enterprise 均可）
- 本机已安装 Git，并确保 `git` 命令在系统 PATH 中可用
- 打开的项目需要是一个 Git 仓库

## 安装方式

1. 在 Visual Studio 插件市场中搜索 `GitBlameForVs` 并安装。
2. 前往 Releases 页面，下载最新的 `.vsix` 安装包并手动安装。
3. 从源码编译，生成产物位于 `bin\Release\GitBlameForVs.vsix`。

## 许可协议

本项目基于 [Apache License 2.0](LICENSE) 开源。

## 贡献

欢迎提交 Issue 或 Pull Request。如果这个插件对你有帮助，也欢迎点个 Star。
