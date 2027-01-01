# StickyNote 桌面便签

[English](README.en.md) · **[下载安装程序（Windows x64）](https://github.com/lexnewgate/stickynote/releases/latest/download/StickyNote-Setup.exe)** · [免安装 ZIP](https://github.com/lexnewgate/stickynote/releases/latest/download/StickyNote-win-x64.zip) · [全部版本](https://github.com/lexnewgate/stickynote/releases)

一款原生 Windows 桌面便签。每张便签都能独立移动、缩放和置顶。断网时照常记录，需要跨电脑使用时，再开启 GitHub 私有仓库同步。

<p>
  <img src="docs/list-zh.png" width="350" alt="便签列表、搜索框和三张不同颜色的便签">
  <img src="docs/note-zh.png" width="305" align="top" alt="带项目符号和格式工具栏的黄色便签">
</p>

## 第一次使用

1. 在 Windows 10 或 11 x64 上下载并双击 **[StickyNote-Setup.exe](https://github.com/lexnewgate/stickynote/releases/latest/download/StickyNote-Setup.exe)**。从 v1.0.0 升级时，请先右键托盘图标选择 **退出**。原有便签和同步设置会自动沿用。
2. 按默认选项安装即可，无需解压、选择目录或提供管理员权限。桌面快捷方式和登录时启动可选。安装完成后自动打开便签，以后可以从开始菜单搜索 StickyNote。
3. 直接输入内容。拖动顶部移动窗口，拖动边缘调整大小。点右上角 **…** 可以换色、置顶、打开列表或删除。
4. 点 **×** 关闭单张便签后，内容仍在列表中。双击系统托盘图标可重新打开列表。从托盘菜单选择 **退出**，下次启动会恢复打开的便签和窗口位置。

## 安装与自动更新

- **安装版** 默认放在 `%LOCALAPPDATA%\Programs\StickyNote`，仅供当前用户使用。程序与便签数据分开。退出程序后，可从 Windows 的「已安装的应用」中卸载，保留本机便签和 GitHub 私有仓库。
- **自动更新** 从 v1.1.0 起，启动约 15 秒后检查一次，之后每 12 小时检查一次 GitHub 上的最新正式版。无需登录或开启便签同步。发现新版会先询问，确认后才下载安装包。应用核对文件大小和 SHA-256，等待同步结束，保存便签，安装并重启。下载或校验失败会继续使用当前版本。
- **手动检查** 可从托盘菜单或「设置 → 检查更新」触发。设置中可关闭自动检查。检查更新使用公开的 GitHub Releases API，不会上传便签内容。
- **免安装版** 完整解压 ZIP，保留 `tools` 文件夹，运行 **StickyNote.exe**。在免安装版中接受更新会切换到安装版，并保留原目录。要继续使用 ZIP，请拒绝安装，退出后手动替换程序目录。两种版本均含 .NET 和 GitHub CLI，无需另装 Git。

当前安装包未做 Windows 代码签名。手动下载后可在 PowerShell 中运行 `Get-FileHash .\StickyNote-Setup.exe -Algorithm SHA256`，与[发布页](https://github.com/lexnewgate/stickynote/releases/latest)的同名 .sha256 文件核对。

## 记录与整理

- 七种便签颜色，支持浅色、深色和跟随系统。设置页可以调字号、开关删除确认和登录 Windows 时自动启动。
- 支持加粗、斜体、下划线、删除线和项目符号。文字按纯文本粘贴。图片可以直接粘贴、拖入或点击图片按钮添加。单击缩略图放大，右键可复制、另存或移除。导入时会转为 PNG，最长边限制为 2,560 像素。
- 列表按最近修改时间排序，可搜索正文。窗口位置、大小、置顶状态分别保存在每台电脑上。界面随 Windows 显示语言切换中文或英文。

| 操作 | 快捷键 |
| --- | --- |
| 新建、关闭、删除 | Ctrl+N、Ctrl+W、Ctrl+D |
| 打开列表、聚焦搜索、清空搜索 | Ctrl+H、Ctrl+F、Esc |
| 加粗、斜体、下划线、删除线 | Ctrl+B、Ctrl+I、Ctrl+U、Ctrl+T |
| 项目符号、窗口置顶 | Ctrl+Shift+L、Ctrl+P |
| 切换到下一个、上一个窗口 | Ctrl+Tab、Ctrl+Shift+Tab |
| 撤销、重做、保存到本机 | Ctrl+Z、Ctrl+Y、Ctrl+S |

## 开启 GitHub 同步

1. 打开 **便签列表 → 设置 → 连接 GitHub**。如果电脑上的 GitHub CLI 已登录，核对弹窗里的账号即可。否则点击 **复制并打开 GitHub**，在 GitHub 页面粘贴一次性代码并授权 GitHub CLI。
2. 确认目标仓库。应用会把本机所有非空便签同步到 **你的账号/stickynote-data**。仓库不存在时会自动创建为私有仓库。请将它专用于便签，个人数据与本项目的公开源码分开存放。
3. 在另一台电脑连接同一账号，从列表打开同步下来的便签。可以在设置里点 **立即同步**，也可以 **暂停同步**，继续在本机编辑。

编辑后约 350 毫秒保存到本机。停止编辑约 6 秒后尝试推送，运行期间每分钟检查一次远端更新。换电脑前建议查看设置里的上次成功同步时间。退出时尚未推送的内容仍保存在本机。

- 应用通过 [GitHub CLI](https://cli.github.com/) 调用 GitHub 的 Git 数据库 API，将一批改动合为一次提交，更新默认分支时不强制覆盖。推送冲突会留待下次同步处理。两台电脑同时编辑一张便签，会保留两个版本。编辑和删除发生冲突时，会保留编辑过的内容。
- 登录信息由 GitHub CLI 管理。它的标准授权范围超出单个便签仓库。暂停同步会保留 CLI 登录状态。账号、仓库身份发生变化，或仓库变为公开时，应用会停止同步。
- 私有仓库没有端到端加密。GitHub 和有仓库读取权限的人可以看到内容。删除会留下删除标记，历史版本仍在 Git 中，移除的图片也可能保留在资源目录。请避免记录密码等敏感信息。

## 数据位置与恢复

在文件资源管理器地址栏输入 `%LOCALAPPDATA%\StickyNote`。退出应用后备份整个文件夹，其中包含 `notes.json`、上一次保存的 `notes.json.bak` 和 `assets\` 图片目录。恢复前先退出并另存当前目录，再还原备份。重新启动后可能再次同步云端版本。

每张便签对应一个可读的 `notes/<id>.md` 文件，包含元数据注释、图片相对路径和有限的 HTML 格式。图片保存在 `assets/<sha256>.png`。如需找回旧内容，可从 GitHub 文件历史中打开旧版本，复制到新便签。暂不支持任意 Markdown 回写、手动改名或直接在仓库删除文件。本应用独立运行，暂不导入微软原版便签数据库，也不通过微软账号同步。

## 自行构建和测试

在 Windows x64 上安装 .NET 10 SDK 和 [Inno Setup 7](https://jrsoftware.org/inno-setup)（含简体中文语言文件），在项目根目录运行以下命令。

```powershell
dotnet run --project tests -c Release
.\build.ps1
```

默认测试会打开临时 WPF 窗口并模拟 GitHub 服务，检查富文本、本地保存、图片同步、冲突、删除和隐私保护。可选的 `--live` 测试会在已登录账号的真实私有仓库写入测试提交，请使用专门的测试账号。构建脚本下载 GitHub CLI v2.108.0，核对 SHA-256 后，将压缩包和校验文件写入 `artifacts\`。

构建脚本同时生成安装程序及其校验文件。可用 `-Iscc` 指定 ISCC.exe 路径，或用 `-ZipOnly` 跳过安装包构建。默认测试也会检查更新版本比较和文件校验。发布新版本时请使用 v主版本.次版本.补丁号 标签，并在正式发布前上传同名的 StickyNote-Setup.exe，以便旧版识别。

使用 [MIT 许可证](LICENSE)。发行包内的 `licenses\` 目录包含 GitHub CLI 和 .NET 的许可说明。
