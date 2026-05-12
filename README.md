# Desktop Calendar

Windows desktop calendar widget with inline tasks, glass themes, China holidays, and autostart.

`Desktop Calendar` 是一个面向 Windows 桌面的日历任务小工具。它可以像桌面挂件一样停留在屏幕上，支持透明、毛玻璃、暗色磨砂等背景风格，并允许你直接在日期格子里记录工作计划、标记完成和标记重要任务。

![月视图主界面](docs/screenshots/month-view.png)

## 主要功能

- **月视图为主**：适合长期放在桌面上，快速查看本月任务安排。
- **年视图 / 月视图 / 周视图**：年视图用于快速总览，周视图用于集中填写一周任务。
- **格子内直接输入任务**：双击日期格空白处即可输入任务，不需要弹窗。
- **原地编辑任务**：双击已有任务即可直接修改内容。
- **任务完成状态**：右键任务可标记完成/未完成；完成后显示勾选、删除线和更低透明度。
- **重要任务**：右键任务可标为重要；重要任务显示星标和红色强调。
- **中国法定节假日**：显示放假日和调休补班日，支持本地缓存。
- **多种桌面背景风格**：支持毛玻璃、透明、无背景、白雾玻璃、灰雾玻璃、暗色磨砂、蓝色亚克力、薄荷玻璃、纸感浅白、石墨深色。
- **可调整透明度和格子高度**：不同视图使用同一个高度滑块，但按视图自动使用不同高度比例。
- **窗口行为友好**：无边框、圆角、可拖动、可右下角缩放；三种视图独立保存尺寸，共享当前窗口位置。
- **开机自启**：使用当前用户级启动项，不需要管理员权限。

![视图和主题效果](docs/screenshots/views-and-theme.png)

## 下载与运行

普通用户建议下载 GitHub Release 中的 Windows 压缩包：

```text
DesktopCalendar-v0.1.0-win-x64.zip
```

解压后双击运行：

```powershell
DesktopCalendar.App.exe
```

发布包是 `win-x64` 自包含版本，不需要单独安装 .NET 运行时。

## 使用方法

### 添加任务

1. 在月视图或周视图中找到日期格。
2. 双击日期格空白区域。
3. 输入任务内容。
4. 按 `Enter` 保存，按 `Esc` 取消。

### 编辑任务

1. 双击已有任务条。
2. 在原位置修改任务文字。
3. 按 `Enter` 保存，按 `Esc` 取消。

### 标记完成、重要或删除

右键任务可以执行：

- 标记为已完成 / 标记为未完成
- 标为重要 / 取消重要
- 删除

删除只会删除当前右键选中的单个任务。

### 切换视图

- 顶部 `年视图`：查看全年任务密度和节假日提示。
- 顶部 `周视图`：查看当前周 7 天，格子更高，适合填写更多任务。
- 点击顶部年月标题：返回月视图。

## 数据保存位置

程序数据保存在当前 Windows 用户目录下：

```text
%AppData%\DesktopCalendar
```

主要任务和设置文件：

```text
%AppData%\DesktopCalendar\calendar-data.json
```

中国节假日缓存：

```text
%AppData%\DesktopCalendar\china-holidays.json
```

## 开机自启说明

勾选界面上的 `开机自启` 后，程序会写入当前用户启动项：

```text
HKCU\Software\Microsoft\Windows\CurrentVersion\Run
```

该方式不需要管理员权限。取消勾选时，只移除本程序自己的启动项。

## 从源码构建

环境要求：

- Windows 10 或更高版本
- .NET 9 SDK

运行测试：

```powershell
dotnet test DesktopCalendar.Tests\DesktopCalendar.Tests.csproj
```

Release 构建：

```powershell
dotnet build DesktopCalendar.sln -c Release
```

生成 Windows x64 自包含发布目录：

```powershell
dotnet publish DesktopCalendar.App\DesktopCalendar.App.csproj -c Release -r win-x64 --self-contained true -o DesktopCalendar.Publish
```

生成后的可执行文件：

```text
DesktopCalendar.Publish\DesktopCalendar.App.exe
```

## 常见问题

### 会同步 Outlook 或 Windows 系统日历吗？

不会。当前版本只使用系统日期、时间和时区，不接入 Outlook、Windows 日历或云同步。

### 任务会上传到网络吗？

不会。任务数据保存在本机 `%AppData%\DesktopCalendar\calendar-data.json`。

### 节假日需要联网吗？

首次或后续更新可联网刷新节假日数据；如果断网，会继续使用内置数据和本地缓存。

### 可以复制给别人使用吗？

可以。建议使用 Release 中的 `DesktopCalendar-v0.1.0-win-x64.zip`，解压后直接运行。

## License

This project is released under the [MIT License](LICENSE).
