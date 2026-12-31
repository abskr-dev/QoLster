[日本語](README.md) · **English**

![QoLster — Quick On-Demand Link Holster](docs/media/banner.png)

**QoLster** (クォルスター) is a Windows launcher for apps, folders, files, and websites. Assign your own keywords, or drop a file onto a registered app to choose what opens it.

## Downloads

[QoLster 1.0.0](https://github.com/abskr-dev/QoLster/releases/tag/v1.0.0) · Windows x64

| Edition | New installation |
| --- | --- |
| QoLster (bundled) | [Install (90 MB)](https://github.com/abskr-dev/QoLster/releases/download/v1.0.0/QoLster-1.0.0-windows-x64.zip) |
| QoLster Lite | [Install (711 KB)](https://github.com/abskr-dev/QoLster/releases/download/v1.0.0/QoLster-Lite-1.0.0-windows-x64.zip) |

**Choose the bundled edition** if unsure. It includes the .NET runtime.

[Requirements](#requirements) · [Quick start](#quick-start) · [Update](#update) · [Demos](#demos) · [Build from source](#build-from-source) · [MIT](LICENSE)

<kbd>Ctrl</kbd> + <kbd>Space</kbd> → Type <code>cmd</code> → Press <kbd>Enter</kbd> to open Command Prompt

[![Type cmd and press Enter to launch Command Prompt](docs/media/launch.gif)](docs/media/launch.mp4)

## Requirements

QoLster runs on Windows x64. **If you're unsure, choose the bundled edition.**

| Edition | Do I need to install .NET? |
| --- | --- |
| Bundled (QoLster) | No. The runtime is included. |
| Lite (QoLster-Lite) | Install the [.NET Desktop Runtime 10 for Windows x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) if it isn't already installed. |

Neither edition requires the .NET SDK to run.

## Quick start

1. Choose an **Install** ZIP from [Downloads](#downloads). For a source checkout, see [Build from source](#build-from-source).
2. Right-click the ZIP, choose **Extract All**, and select a new folder you can write to.
3. Open the extracted folder and double-click **`QoLster.exe`**. If you cannot find it, search the extracted folder for `QoLster.exe` in File Explorer. Keep the other extracted files alongside it.
4. In the first-run guide, confirm the hotkey and storage location. Portable mode keeps your data next to the app.
5. In the app picker, leave **Command Prompt** checked and confirm. Try the shortcut above.

Press <kbd>Tab</kbd> to cycle through matches, <kbd>F2</kbd> to edit a keyword, or <kbd>Esc</kbd> to hide QoLster.

## Update

This first public release includes install ZIPs only. When an update ZIP becomes available, follow these steps.

1. Choose the **Update** ZIP for your edition from [Downloads](#downloads). **Leave it zipped.**
2. In QoLster, select **… → ZIP から更新…** (Update from ZIP), choose the file, and confirm the version.
3. QoLster restarts with your shortcuts and settings intact. To restore only the previous program files, select **… → 以前のバージョンに戻す…** and pick a ZIP from `backup`.

The standalone `-windows-x64.zip` and GitHub source archives cannot be used for updates. The built-in update check searches a configured folder.

## Demos

<details open>
<summary>Right-click an app and select “Run as administrator”</summary>

[![Run Command Prompt as administrator from the context menu or with Ctrl + Enter](docs/media/admin.gif)](docs/media/admin.mp4)

</details>

<details open>
<summary>Drop a file onto a compatible app. Open a CSV in Excel or VS Code, or a PNG in Paint.</summary>

[![Drag a file onto the app you want to open it with](docs/media/open-with.gif)](docs/media/open-with.mp4)

</details>

<details open>
<summary>Drop folders and apps into QoLster or paste a URL into the search box to add a shortcut</summary>

[![Add a folder and Notepad by dragging them into QoLster, then paste a GitHub URL with Ctrl + V](docs/media/register.gif)](docs/media/register.mp4)

</details>

## Build from source

### Dependencies

| Component | Purpose |
| --- | --- |
| .NET 10 (WPF and Windows Forms) | Desktop interface and system tray icon |
| SQLite (Windows `winsqlite3.dll`) | Stores usage history. No separate installation is required. |
| [YamlDotNet 18.1.2](YamlDotNet-LICENSE.txt) | Reads and writes shortcuts and settings. Both editions include it. |

### Development environment


<details>
<summary>Run locally with .NET 10 SDK and PowerShell 7</summary>

On Windows x64, run the following command from the repository root. The first run restores dependencies from NuGet.

~~~powershell
dotnet run --project QoLster.csproj -c Debug
~~~

</details>

[Usage and build guide](GUIDE.md) · [Changelog](CHANGELOG.md) · [Privacy](docs/プライバシー.html) (all in Japanese)

QoLster is developed through “vibe coding,” using natural language prompts to guide generative AI.

## License

QoLster’s code, documentation, logo, and icons are available under the [MIT License](LICENSE). Third-party assets and libraries retain their respective licenses.
