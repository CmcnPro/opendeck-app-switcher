# OpenDeck 应用启动与切换

[English](README.md) | 简体中文

Windows 版 OpenDeck 插件，可与 Mirabox M18 设备插件一起使用。每个按键可选择桌面 `.exe` 或 Windows 商店应用：按下时尝试切换到现有窗口（最小化时恢复）；否则启动该程序。插件自动提取应用图标并显示在按键上。

## 功能

- 启动桌面 EXE 或 Windows 商店打包应用；窗口已存在时尝试切换到该窗口。
- 自动显示应用图标，不同按键可配置不同应用。
- 使用文件选择框或可搜索的 Windows 商店应用列表选择应用。
- 跟随 OpenDeck 的 English 或简体中文语言设置。

## 下载与安装

1. 从 [GitHub Releases](https://github.com/CmcnPro/opendeck-app-switcher/releases) 下载 `app-switcher-win-x64.zip`。Windows x64 版本为自包含构建，无需另行安装 .NET。
2. 完全退出 OpenDeck（包括系统托盘），解压后将其中的 `com.local.appswitcher.sdPlugin` 文件夹复制到 `%APPDATA%\opendeck\plugins\`。更新时先备份旧插件目录中需要保留的文件，再用解压出的文件夹替换旧目录。
3. 重新启动 OpenDeck，将需要的动作添加到按键。按键设置由 OpenDeck 保存，不在插件目录中。

## 安装

以下命令在本插件目录执行。发布的可执行文件和依赖不纳入 Git；从仓库获取源码后，先按下方「构建与测试」中的命令发布。插件目录为 `plugin/com.local.appswitcher.sdPlugin`，然后运行本目录的 `install.ps1`，或在 PowerShell 中执行：

```powershell
powershell -ExecutionPolicy Bypass -File .\install.ps1
```

脚本复制到 `%APPDATA%\opendeck\plugins\com.local.appswitcher.sdPlugin`，不会覆盖同名目录。**完全退出 OpenDeck（包括系统托盘）并重启**，在动作列表的「Application Switcher」中找到「启动或切换应用」，拖到 M18 按键上。

如果之前安装过本插件，先完全退出 OpenDeck，再运行 `powershell -ExecutionPolicy Bypass -File .\update.ps1` 更新，然后重启 OpenDeck。已配置的按键设置会保留。

本构建依赖 **.NET 10 Windows Desktop Runtime x64**；也可自行发布为 self-contained。无需另行安装 Node.js 才能运行插件。

## 使用

1. 点击放置好的动作，在属性面板中点「浏览…」选择 EXE，或粘贴完整路径后移开输入框以保存。支持用 `%变量名%` 表示路径。对于商店应用，点「选择 Windows 商店应用…」，在弹出窗口搜索并选择应用（列表加载可能需要几秒）。
2. 等待图标刷新，然后按设备按键测试；每个按键可以配置不同的应用。重复按键会聚焦已有窗口，不会有窗口时启动程序。
3. 如果找不到程序，按键显示警告；请检查路径是否仍然有效。

## 语言

插件跟随 OpenDeck 的语言设置，支持 English 和简体中文；其他语言回退到 English。切换语言后重新打开动作设置，必要时重启 OpenDeck。目前 OpenDeck 直接使用 manifest 中的分类标题，因此分类标题保持英文。

## 已知限制

- 商店应用列表来自当前用户的 `Get-StartApps`，筛选带 `!` 的打包应用 ID；不在列表中的应用不能通过此选择器配置。启动通过 Windows AppsFolder；部分应用窗口由其他进程承载或隐藏，切换可能受限。商店应用图标由 Windows Shell 提供，分辨率取决于 Shell 返回的图标。
- 不直接支持快捷方式、网址、启动参数或脚本。
- 判断依据是**窗口所属进程的完整 EXE 路径**，不匹配只是启动器、子进程或以不同路径运行的窗口；没有可见主窗口的后台程序也会再次启动。多个窗口匹配时选择第一个，并非逐个循环。
- Windows 的前台焦点限制、管理员权限差异、虚拟桌面等因素可能阻止切换。某些程序的窗口由其他进程承载，或 EXE 图标与任务栏实际图标不同，均可能影响结果。
- 读取不到图标时会回退到插件默认图标。若此前在 OpenDeck 手动覆盖过按键图像，请在图像编辑中恢复默认再试。
- 文件选择框打开失败时，可检查插件目录下的 `plugin.log`，或直接粘贴路径。

## 已测试环境

以下是本机自动测试使用的环境，并非完整兼容性列表：

| 项目 | 环境 |
| --- | --- |
| 操作系统 | Windows 11 Pro x64，构建号 26300.10251 |
| .NET SDK | 10.0.203 |
| .NET Windows Desktop Runtime | 已安装 10.0.7 和 10.0.16 |
| Node.js | 26.12.1 |
| OpenDeck | 已安装 2.14.3；协议测试使用模拟宿主，而非运行中的 OpenDeck |
| 设备 | Mirabox M18 是目标设备；上述自动测试未验证实体设备 |

本机协议测试通过：注册、EXE 图标生成、无效路径处理和本机已安装打包应用的图标。该测试不能证明商店应用实际启动或窗口激活成功。

## 构建与测试

需要 .NET 10 SDK：

```powershell
dotnet publish .\src\AppSwitcher.csproj -c Release -r win-x64 --self-contained false -o .\plugin\com.local.appswitcher.sdPlugin
node .\tests\protocol.cjs
```

测试模拟 OpenDeck WebSocket，检查注册、EXE 图标 PNG、无效路径图标重置及报警，以及本机某个打包应用的图标；实际硬件、商店应用启动和窗口激活仍需手动测试。插件异常会写入插件目录下的 `plugin.log`。

## 发布新版本

推送版本标签（例如依次执行 `git tag v1.2.0` 和 `git push origin v1.2.0`）后，GitHub Actions 会构建自包含的 Windows x64 ZIP 并发布 GitHub Release。包含 `-` 的标签会标记为预发布。打标签前请更新 manifest 版本号。

## 许可证

本项目采用 [GNU Affero General Public License v3.0 only](LICENSE)（AGPL-3.0-only）许可证。
