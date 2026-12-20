# 术语

代码、界面和文档里统一使用下面的说法。

| 术语 | 代码里的名字 | 含义 |
| --- | --- | --- |
| 上游 | upstream | 原作者的仓库 `batuhanbecel/TaskbarLogiBattery` |
| 旧版 | legacy | 改名之前的程序 TaskbarLogiBattery，包括上游发布的版本 |
| 托盘图标 | tray icon | 通知区域（时钟旁）里的图标 |
| 任务栏文字 | taskbar widget | 直接画在任务栏里的“设备图标 + 百分比” |
| 浮窗 | flyout | 点击托盘图标或任务栏文字后弹出的设备列表 |
| 跟随 Windows | `Language = 0` | 界面语言取 Windows 显示语言：土耳其语、中文之外的系统一律用英文 |
| 设备样式 | `Icons.Style.Device` | 托盘图标的三种样式之一，另外两种是电池和百分比 |
| 轮廓图标 | `DeviceIcon` | 设备样式下鼠标、键盘、手柄的图标：轮廓 + 表示电量的填充 |
| 小记号 | mark | 轮廓图标里的滚轮、按键、摇杆 |
| 填充边界 | fill edge | 填充部分最上面的那一行像素；它和它下面的行都是填充 |
| 近似电量 | `BatteryReading.Approximate` | 设备只报告档位、不报告百分比时换算出来的电量，浮窗里前面带 `~` |
| 槽位 | XInput slot | XInput 给手柄分配的 4 个位置之一；Xbox 手柄按槽位识别 |
| 软件标识 | HID++ software id | HID++ 请求里的 4 位数字，程序靠它在设备的回复里认出哪条是给自己的 |
