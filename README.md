# 桌面待办

一个适合个人使用的 Windows 桌面待办工具。应用以透明窗口显示在桌面右上角，不会持续置于其他软件窗口之上。

## 直接使用

如果只想使用软件，不需要安装 .NET 或编译源码：

1. 在 GitHub 页面点击 `Code`，选择 `Download ZIP`。
2. 解压后进入 `app` 文件夹。
3. 双击 `桌面待办.exe` 即可运行。

`app\桌面待办.exe` 是 Windows x64 自包含单文件版本。首次运行时，程序会在 EXE 所在目录生成待办数据和界面设置文件。

## 功能

- 新增、完成、删除待办事项
- 工作、生活两个分类筛选
- 显示事项创建日期（月/日）
- 清理已完成事项
- 双击标题恢复到桌面右上角
- 设置背景颜色、透明度和字体颜色
- 调整后实时预览外观
- 可选开机自启
- 支持 `Esc` 关闭窗口
- 数据保存在程序目录，便于个人备份和迁移

## 目录

```text
app/                         可直接运行的最新单文件 EXE
TodoDeskWpf/                 WPF 源码
docs/                        使用、开发和发布说明
start_todo.bat               开发版可见窗口启动脚本
start_todo.vbs               开发版静默启动脚本
publish_single_file_exe.bat  生成自包含单文件 EXE
release/                     本机发布产物，不提交到 Git
```

## 开发运行

环境要求：Windows 10/11 和 .NET 8 SDK。首次运行前先还原并编译：

```powershell
dotnet restore .\TodoDeskWpf\TodoDeskWpf.csproj
dotnet build .\TodoDeskWpf\TodoDeskWpf.csproj -c Release
```

编译成功后，可以双击根目录的 `start_todo.bat` 启动；不希望出现命令行窗口时使用 `start_todo.vbs`。

如果本机保留了项目目录中的 `.dotnet`，也可以把上面的 `dotnet` 替换成 `.\.dotnet\dotnet.exe`。`.dotnet` 不会提交到 Git，因为它是本机 SDK 文件。

## 发布

双击 `publish_single_file_exe.bat`，或在 PowerShell 中运行：

```powershell
.\publish_single_file_exe.bat
```

脚本生成 Windows x64 自包含单文件版本，发布结果写入 `release\单文件EXE发布`。本地发布目录和 ZIP 不进入 Git；需要更新仓库中的可运行版本时，将最新 EXE 复制到 `app\桌面待办.exe` 后再提交。

更完整的说明见：

- [使用说明](docs/使用说明.md)
- [开发说明](docs/开发说明.md)
- [发布说明](docs/发布说明.md)
- [简历项目描述](docs/简历项目描述.md)
