# Git Blame for Visual Studio

[English](README.md) | [简体中文](README.zh-CN.md)

在 Visual Studio 编辑器中，光标所在行会自动显示 Git blame 信息。无需切换窗口，即可查看这一行代码的修改者、修改时间和提交原因。

> [!NOTE]
> 这是自用的插件，功能和交互可能随时做出颠覆性改动，不保证向后兼容。

![preview](assets/preview.gif)

## 功能特性

- **行内 blame 提示**：光标所在行的行尾显示作者、时间和提交说明。
- **悬停查看完整信息**：鼠标悬停在 blame 文本上，可查看完整 commit hash、作者、精确时间和完整提交说明。如果 blame 文本正好出现在光标下方，需要把光标移开再重新悬停才会展开。
- **点击后保持打开**：在完整信息内部点击后，光标移开也不会收起，只有焦点转移到别处时才关闭。

## 环境要求

- Visual Studio 2026（日常使用并验证的版本，其他版本未测试）
- 本机已安装 Git，并确保 `git` 命令在系统 PATH 中可用
- 打开的项目需要是一个 Git 仓库

## 安装方式

1. 从 [Visual Studio 插件市场](https://marketplace.visualstudio.com/items?itemName=dl.Gittoy) 安装 `Git Blame for Visual Studio`。
2. 前往 [Releases 页面](https://github.com/zlindeng/GitBlameVS/releases) 下载最新的 `.vsix` 安装包并手动安装。

## 许可协议

本项目基于 [Apache License 2.0](LICENSE) 开源。

