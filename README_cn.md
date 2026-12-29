# deepseek-taskbar-pet

[日本語](README.md) | **简体中文**

一款 Windows 常驻应用：角色从任务栏探出头来，用对话气泡告诉你 Codex 和 DeepSeek Harness（dsh）的工作状态。平时只露出头顶。可以只用其中一个，也可以两个同时使用。

这是个人制作的非官方应用，与 DeepSeek 和 OpenAI 无关。

| 状态 | Codex 的钩子 | dsh 的触发时机 | 显示 |
| --- | --- | --- | --- |
| 待机 | 无 | 无 | 只露出头顶 |
| 输入中 | 应用的输入框里有尚未发送的文字（不使用钩子） | 同左 | 立即露出大约半张脸，6 秒后说一句台词，之后每 30 秒说一句 |
| 开始 | `UserPromptSubmit` | 回合开始 | 露出全身并说一句台词（5 秒） |
| 工作中 | “开始”显示结束之后 | 同左 | 保持露出全身，每 30 秒说一句台词 |
| 等待批准 | `PermissionRequest` | 等待批准或等待回答问题 | 露出全身，台词一直显示到等待结束 |
| 完成 | `Stop` | 回合结束 | 露出全身并说一句台词，10 秒后回到待机 |
| 中断 | `Interrupt` | 因中断或错误而结束 | 露出全身并说一句台词，5 秒后回到待机 |

有多个会话同时运行时，要等全部结束后才会回到待机。只要有一个会话在等待批准，就优先显示等待批准。在工作中或等待批准期间输入下一条指令时，不会切换为输入中的显示。

当某个屏幕的最前面是全屏视频或游戏时，该屏幕上会隐藏待机、输入中和工作中的角色。开始、等待批准和完成仍会显示。

## 鼠标操作

- **单击：** 待机时会随机露出一半或全身并说一句台词，5 秒后返回。已经出来时，会保持露出的比例不变，说一句台词
- **拖动：** 沿任务栏左右移动。位置会保存到设置文件
- **右键单击：** 打开菜单，包括“预览效果”“移动到显示器”“对输入中的文字作出反应”“言語 / 语言”“编辑设置和台词”“退出”（与右键单击托盘图标相同）。只有一个显示器时，无法选择“移动到显示器”

点击图片的透明部分和对话气泡时，会直接作用于后面的窗口。

## 安装

从 [Releases](https://github.com/swirhen/deepseek-taskbar-pet/releases/latest) 下载并运行 `DeepSeekTaskbarPet-Setup-<版本>.exe`，然后选择日语或简体中文。支持 64 位的 Windows 10（1809 及以上）和 Windows 11。不需要管理员权限，也不需要另外安装 .NET。程序会安装到 `~\.ds-taskbar-pet`，并在所选的应用（Codex、dsh）中登记通知设置。还可以选择是否在登录 Windows 时自动启动。

由于没有数字签名，运行时 Windows 可能会显示警告。

Codex 需要你查看并批准钩子之后才会开始通知。如果 dsh 正在运行，请重新启动它。

更新时直接覆盖安装即可，设置和台词会保留。从 Windows 的“已安装的应用”中卸载时，Codex 和 dsh 中的登记也会一并移除。卸载时可以选择是否删除设置和台词文件。

如果之后才开始使用 Codex 或 dsh，请重新运行安装程序，或在 `~\.ds-taskbar-pet` 中运行以下命令。加上 `-Remove` 可以移除登记。

```powershell
powershell -ExecutionPolicy Bypass -File .\install-hooks.ps1   # Codex
powershell -ExecutionPolicy Bypass -File .\install-dsh.ps1     # dsh
```

## 设置

在 `~\.ds-taskbar-pet\settings.json` 中可以修改大小、位置、秒数和台词。各项说明写在文件里。保存后立即生效。

台词按场景写在 `lines` 中。写多句时，会从中随机选择一句。

| 项目 | 场景 |
| --- | --- |
| `typing` | 输入中（不能使用 `{title}`） |
| `start` | 开始 |
| `working` | 工作中 |
| `permission` | 等待批准 |
| `done` | 完成 |
| `interrupted` | 中断 |
| `clickHidden` | 待机时被点击而出来 |
| `clickShown` | 已经出来时被点击 |

台词中的 `{title}` 会替换为会话标题（例如 `"“{title}”\n正在等待批准"`）。超过 20 个字符的标题会被截短。还没有标题时，不会选用包含 `{title}` 的台词，因此请至少写一句不包含它的台词。标题中可能含有你输入的部分内容。

变为输入中之后到说第一句台词的秒数用 `typingDelaySeconds` 修改，之后的间隔用 `typingIntervalSeconds` 修改，露出的比例用 `typingPeek` 修改。被点击后只露出一半时，也使用 `typingPeek`。取消勾选右键菜单的“对输入中的文字作出反应”（`typingEnabled` 会变为 `false`），或把 `typingIntervalSeconds` 设为 0 时，不检查是否正在输入。设为 0 期间，无法选择该菜单项。从 1.0.0 更新时，`settings.json` 中没有这些项目，需要修改时请自行添加（`typingEnabled` 会在通过菜单切换时自动添加）。

修改 `port` 后，请重新启动桌宠，并重新运行 `~\.ds-taskbar-pet` 中的 `install-hooks.ps1` 和 `install-dsh.ps1`。

把透明背景的 PNG 图片保存为 `~\.ds-taskbar-pet\pet.png` 并重新启动，就会换成该图片。

### 语言

通过右键菜单的“言語 / 语言”切换。当前的设置会保存到 `settings.json_ja` 或 `settings.json_cn`，然后把目标语言的文件复制为 `settings.json`。修改过的台词会按语言分别保留，位置、显示器、大小和秒数则会沿用。

## 开发

需要 .NET 10 SDK 和 Inno Setup 6。

```powershell
.\build.ps1            # 在 dist 中生成安装程序
```

版本号由 `DeepSeekTaskbarPet.csproj` 中的 `Version` 决定。修改 `dsh\taskbar-pet.mjs` 或登记脚本后，也需要重新生成安装程序并重新安装。

### 发布

1. 提高 `DeepSeekTaskbarPet.csproj` 中的 `Version`
2. 把发布说明写在 `release-notes/v<版本>.md` 中。如果不写，GitHub 会根据变更列表自动生成
3. 提交并推送，然后推送相同版本的标签

```powershell
git tag v1.0.1
git push origin v1.0.1
```

GitHub Actions 会生成安装程序，并附上说明和 SHA-256 进行发布。如果标签与 `Version` 不一致，则会失败而不发布。在 Actions 页面手动运行时，只生成安装程序，不会发布。

### 添加语言

要添加语言时，请修改 `src\Texts.cs`、`settings.json_<语言>`、`installer\setup.iss` 以及两个登记脚本中的文字。`installer\ChineseSimplified.isl` 是 Inno Setup 官方仓库中的简体中文翻译。

## 工作原理

Codex 的钩子（`curl.exe`）和 dsh 的插件（`dsh\taskbar-pet.mjs`）向 `http://127.0.0.1:47831/hook` 发送通知，由桌宠接收。即使桌宠没有运行，也不会影响 Codex 和 dsh。Codex 的通知中包含的提示词和工具输出既不会保存，也不会显示。dsh 的插件只发送通知类型、会话的编号和标题以及进程编号。

如果发送方没有通知完成就退出了，或者 60 分钟内没有收到任何通知，就会回到待机。

### 输入中

- 两个应用都没有通知正在输入的机制，因此通过 Windows 的 UI Automation，每秒查看一次 Codex 和 DeepSeek Harness 桌面应用的输入框来判断。为了判断有没有文字，只会取得开头的几个字符，不会保存、显示或发送。
- 不支持 Codex 的 CLI 和 VS Code 扩展，也不支持在浏览器中打开的 dsh。
- 由于依赖界面结构，应用更新后可能会失效。即使失效，也不影响开始、完成等通知。

### Codex

- 没有钩子能告知是否已批准，因此在收到与等待批准的工具同类的 `PostToolUse` 时，才会回到工作中。批准了耗时较长的命令后，等待批准的显示会持续到命令结束。
- 钩子不提供标题，因此从 Codex 写入的 `~/.codex/session_index.jsonl` 中查找。这不是公开的规范，Codex 更新后可能无法读取。新会话的标题在开始几秒后才会生成，所以赶不上最初的“开始”。`codex exec` 的会话没有标题。
- 钩子无法提供进程信息，因此当所有 `codex.exe` 都退出时，就视为 Codex 的会话已结束。
- `~/.codex/hooks.json` 由 Codex 的应用、CLI 和 VS Code 扩展共用，使用其中任何一个都会有反应。
- Codex 会根据环境用 `cmd` 或 PowerShell 运行钩子。为了两者都能运行，命令用 `cmd.exe /c "..."` 包了起来。
- 钩子的批准也按排列顺序记录，因此 `install-hooks.ps1` 会添加到现有钩子的后面。

### DeepSeek Harness

- `~/.dsh/cordis.patch.yml` 适用于所有配置。使用其他设置文件夹时，请用 `install-dsh.ps1 -DshHome <文件夹>` 登记。
- 官方的 `@deepseek-ai/dsh-hooks-codex` 不支持等待批准，因此使用专用插件。
- 等待批准是通过介入 `approval/request` 和 `user-questions/request` 来判断的，不会影响回答。0.5 秒内就决定的不会显示。
- 不显示子代理的开始和完成。子代理的等待批准会作为父会话的等待批准显示。
- 已在 dsh 0.3.0-rc.4 和 0.4.0-alpha.1 的 headless 配置中确认可以运行。

## 署名

- **角色：** 以 DeepSeek 为原型的二次创作角色“大肥鱼（Big Fat Fish）”，并非 DeepSeek 官方角色
  - 原作鲸鱼娘“溟月”：上善无形（[Bilibili](https://space.bilibili.com/4456176)），CC BY-NC-SA 4.0（[作者声明](https://www.bilibili.com/opus/1231977657712771073)）
  - 女仆造型二次设计：ZipZipPipe（[Bilibili](https://space.bilibili.com/4168597)），CC BY-NC-SA 4.0（[作者声明](https://t.bilibili.com/1231980045693616162)）
- **原图：** 以[“哦鲸鲸……”](https://xn--pssy23gqgbz2d718b.com/works/deepseek202609150035.html)之名流传的同人图，作者不明
- **加工：** swirhen（去除气泡和背景并放大）

角色和原图的权利归各自的作者所有。如果你知道原图的作者，或者你是作者并认为不宜使用，请通过 [Issues](https://github.com/swirhen/deepseek-taskbar-pet/issues) 告知。我会更正署名或更换图片。

## 许可证

- **程序：** [MIT License](LICENSE)
- **图片（`assets\pet.png` 和 `assets\pet.ico`）：** [CC BY-NC-SA 4.0](assets/LICENSE)（署名-非商业性使用-相同方式共享 4.0 国际）。沿用其所依据的原作和二次设计的条款。不属于 MIT License 的适用范围。嵌入在应用和安装程序中的图片也一样
- **`installer\ChineseSimplified.isl`：** Inno Setup 官方仓库中的文件，遵循其自身的条款

图片的条款如下。

- **署名：** 使用时，请注明上面的署名并附上[许可证](https://creativecommons.org/licenses/by-nc-sa/4.0/deed.zh-hans)的链接。如果修改了图片，也请说明
- **非商业性使用：** 不得用于商业目的
- **相同方式共享：** 分发修改后的图片时，必须同样采用 CC BY-NC-SA 4.0

署名示例：

> Image from DeepSeek Taskbar Pet, edited by swirhen from a fan art by an unknown artist, based on the whale girl "溟月" by 上善无形 and the maid design by ZipZipPipe, licensed under CC BY-NC-SA 4.0

应用和安装程序中包含图片，因此原样再分发时也要遵守图片的条款。用于商业用途时，请替换图片。
