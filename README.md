# Git Blame for Visual Studio

[English](README.md) | [简体中文](README.zh-CN.md)

Displays Git blame information inline for the line under the cursor in the Visual Studio editor. No context switching is required to see who changed a line, when it was changed, and why.

> [!NOTE]
> This extension is built and maintained for personal use. Features and behavior may change drastically between versions, including incompatibly.

![preview](assets/preview.gif)

## Features

- **Inline blame information**: Displays the author, timestamp, and commit message at the end of the line under the cursor.
- **Full details on hover**: Hover over the blame text to view the full commit hash, author, exact timestamp, and complete commit message. If the blame text appears right under the pointer, move the pointer away and back over it to open the details.

## Requirements

- Visual Studio 2026, which is the version used for daily work; other versions have not been tested
- Git installed locally and the `git` command available in the system PATH
- The opened project must be a Git repository

## Installation

1. Search for `GitBlameForVs` in the Visual Studio Marketplace and install it.
2. Go to the Releases page, download the latest `.vsix` package, and install it manually.
3. Build from source. The output is generated at `bin\Release\GitBlameForVs.vsix`.

## License

This project is licensed under the [Apache License 2.0](LICENSE).

