# Git Blame for Visual Studio

[English](README.md) | [简体中文](README.zh-CN.md)

Displays Git blame information inline for the line under the cursor in the Visual Studio editor. No context switching is required to see who changed a line, when it was changed, and why.

> [!NOTE]
> This extension is built and maintained for personal use. Features and behavior may change drastically between versions, including incompatibly.

![preview](assets/preview.gif)

## Features

- **Inline blame information**: Displays the author, timestamp, and commit message at the end of the line under the cursor.
- **Full details on hover**: Hover over the blame text to view the full commit hash, author, exact timestamp, and complete commit message. If the blame text appears right under the pointer, move the pointer away and back over it to open the details.
- **Stays open when clicked**: Clicking inside the details keeps them open even after the pointer leaves; they close when something else takes focus.

## Requirements

- Visual Studio 2026, which is the version used for daily work; other versions have not been tested
- Git installed locally and the `git` command available in the system PATH
- The opened project must be a Git repository

## Installation

1. Install `Git Blame for Visual Studio` from the [Visual Studio Marketplace](https://marketplace.visualstudio.com/items?itemName=dl.Gittoy).
2. Download the latest `.vsix` package from the [Releases page](https://github.com/zlindeng/GitBlameVS/releases) and install it manually.

## License

This project is licensed under the [Apache License 2.0](LICENSE).

