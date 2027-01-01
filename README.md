# StickyNote 桌面便签

[English](README.en.md) · [下载 Windows x64 安装版](https://github.com/lexnewgate/stickynote/releases/latest/download/StickyNote-Setup.exe) · [免安装 ZIP](https://github.com/lexnewgate/stickynote/releases/latest/download/StickyNote-win-x64.zip)

我喜欢用 Windows 自带的便签，想到什么就随手写下来，贴在桌面上。但我也想把便签存在自己的 GitHub 仓库里，改错了能翻回旧版本，哪天换了软件也能直接读到原来的内容。于是我做了 StickyNote。

## 和 Windows 自带便签有什么不同？

- **同步到自己的 GitHub。** [Windows 自带便签](https://support.microsoft.com/en-us/windows/apps/stickynotes/get-started-with-sticky-notes)通过微软账号同步。StickyNote 默认只保存在本机，连接 GitHub 后，每张便签都会在你的私有仓库里存成一个 Markdown 文件。想找回改动前的内容，可以在 GitHub 上查看这个文件的历史记录。
- **给便签加标题。** 点击便签顶部的「添加标题」，输入后按回车就能接着写正文。在列表里，把鼠标移到便签上，点击时间旁边也能编辑标题。标题可以留空，也能用来搜索。连接 GitHub 后，标题会随正文一起同步。
- **单张便签可以置顶。** 在便签右上角选择 **… → 窗口置顶**，切到其他应用时还能看到它。

两款应用的便签彼此独立。StickyNote 不会自动导入 Windows 自带便签里的内容。

## 怎么连接 GitHub？

只想在本机记录，可以跳过这一步。需要同步时，准备一个 GitHub 账号即可，无需安装 Git 或提前建仓库。

1. 按 **Ctrl+H** 打开便签列表，点击右上角的 **设置 → 连接 GitHub**。
2. 如果出现一次性代码，点击 **复制并打开 GitHub**，在浏览器里粘贴代码，按提示授权 GitHub CLI。如果已经登录，直接核对弹窗中的账号。
3. 确认目标是 **你的账号/stickynote-data**。如果仓库还不存在，StickyNote 会自动创建私有仓库。确认后，本机所有非空便签和图片都会上传。
4. 在另一台电脑上连接**同一个 GitHub 账号**，就能在列表里看到同步过来的便签。之后会自动同步，也可以在设置里点 **立即同步**。

请保持仓库私有。删除便签后，旧内容仍可能保留在 Git 历史中。
