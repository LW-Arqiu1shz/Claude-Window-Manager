# 小克窗口管理器 · Claude-Window-Manager

<img src="图标原图_1024.png" width="128" align="right" alt="icon">

让 Windows 的窗口切换和置顶顺手一点的小工具~
贴靠在一起的窗口在 Alt+Tab 里只算一组，不会再切错；标题栏右键直接置顶。

当前版本 1.1.1 · [更新记录](CHANGELOG.md)

## 功能

- **Alt+Tab 分组**：左右各一半、四分之一等贴靠在一起铺满屏幕的窗口，只显示成一个「组」，组里的窗口不再单独出现。
  选中组会把整组一起带到前面。按住 Alt 时 Tab / Shift+Tab / 方向键换选择，Esc 取消，也能直接用鼠标点。
- **标题栏右键置顶**：右键窗口标题栏只弹出「置顶」或「取消置顶」。想要原来的系统菜单就按住 Shift 再右键，或按 Alt+空格。
- **没有标题栏的软件**（比如 HMCL 启动器）：选中窗口按 **Win+Ctrl+T** 切换置顶；或者右键托盘图标 →「置顶窗口」，在列表里点它。
- **Win+Tab / 任务视图按钮**：也换成小克的界面，分组窗口只显示一次。松开按键不会关，点选或回车切换；需要虚拟桌面时点底部的「打开系统任务视图」，或者再按一次 Win+Tab。
- **游戏里也能用**：托盘菜单勾上「以管理员身份运行」，在管理员权限的程序（比如一些游戏）里 Alt+Tab 和置顶也能正常用；这时开机自启改用计划任务，开机不弹 UAC。
- 托盘菜单里可以分别开关各个功能、设置开机自动启动。只显示当前虚拟桌面的窗口，支持高 DPI。

## 安装

1. 到 [Releases](https://github.com/LW-Arqiu1shz/Claude-Window-Manager/releases/latest) 下载 `Claude-Window-Manager-版本号.zip` 并解压
2. 双击 `小克窗口管理器.exe`，它会待在任务栏右下角的托盘里
3. 详细用法见压缩包里的 `使用说明.txt`

只在 Windows 11 上测试过。需要 .NET Framework 4.x（Windows 10 / 11 自带）。
用管理员权限打开的窗口没法置顶，除非也用管理员身份运行小克窗口管理器。

## 从源码编译

不用装任何东西，用 Windows 自带的 .NET Framework 编译器：

```powershell
powershell -ExecutionPolicy Bypass -File 打包方法.ps1
```

编译结果默认放在这个文件夹的**上一层**（`..\小克窗口管理器.exe`），也可以用 `-Out 路径` 指定。
整个程序就一个文件 `ClaudeWindowManager.cs`（C# 5，WinForms + Win32 API）。

## 作者

- **Arqiu-owo**：设计
- **Claude**（Anthropic）：代码
- 图标：豆包

## 许可证

- 代码：[LGPL-3.0](LICENSE)
- 图标 `小克窗口管理器.ico` / `图标原图_1024.png`：CC BY-NC-SA 4.0
