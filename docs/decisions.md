# 设计决定

这里记录已经和维护者确认过的设计决定，新的写在最下面。术语见 [glossary.md](glossary.md)。

## 自动更新只跟随本仓库的 Release

- **决定**：更新器（`src/Updater.cs` 里的 `Updater.Repo`）指向 `lovesmall/taskbar-peripheral-batteries`，不再指向上游 `batuhanbecel/TaskbarLogiBattery`。
- **原因**：本仓库是在上游基础上改过的版本。继续跟随上游的话，上游一发新版，自动更新就会把本地改动整个替换掉。
- **影响**：本仓库还没有 Release 时，自动检查找不到新版本，什么都不做；手动点“Check now”会提示连不上 GitHub。要发新版：改 `src/AssemblyInfo.cs` 里的版本号，再推一个 `v1.2.3` 这样的 tag。
- **没有改的地方**：安装程序里的发布者链接、winget 清单仍然是上游的信息。tag 触发的 “Submit to winget” 步骤没有上游的令牌，会失败，但不影响 Release 本身。

## 界面语言增加简体中文

- **决定**：语言设置（注册表里的 `Language`）新增取值 3 = 简体中文；0 仍然表示跟随 Windows。Windows 显示语言是中文（包括繁体中文系统）时，跟随的结果是简体中文。
- **写法**：所有界面文字都经过 `L.T(英文, 土耳其文, 中文)`，三种语言写在同一处，新增文字时不会漏掉某一种。
- **安装程序**：Inno Setup 自带的语言里没有中文，所以安装界面仍是英文。英文安装界面原本会把程序语言固定成英文；现在在中文 Windows 上不写这个值，装完后程序跟随 Windows 显示中文。
- **测试**：`test.bat` 把 `src\*.cs` 和 `tests\*.cs` 一起编译成 `Tests.exe` 并运行，CI 每次构建都会跑。界面本身（托盘、菜单、浮窗）没有自动化测试，需要手动检查。
