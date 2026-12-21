# EC Sound · ECT

**Windows 蓝牙音频控制中心 / Bluetooth audio for Windows**  
Windows 11 x64 · 简体中文 / English / Bahasa Indonesia · 免费开源 / Free and open source · GPL-3.0-only

[MSI 安装版 / Installer](https://github.com/AlanZChina/AuraAudio/releases/latest/download/ECSound.msi) · [便携版 / Portable](https://github.com/AlanZChina/AuraAudio/releases/latest/download/ECSound.exe)

<img src="Icons/xm5-0.png" width="130" alt="Headphones"> <img src="Icons/pro-0.png" width="130" alt="In-ear"> <img src="Icons/wf5-0.png" width="130" alt="Buds"> <img src="Icons/hooks-4.png" width="130" alt="Ear hooks"> <img src="Icons/d32-0.png" width="130" alt="Speaker">

## Quick start

Install the MSI or run the portable EXE. The installer replaces Aura Audio 0.2. Quit any portable copy separately. The app follows your system language by default. Use the globe menu to switch languages. Select a paired classic Bluetooth audio device, click its picture and choose a design and finish. Reconnecting temporarily interrupts audio. EC Sound does not switch the Windows default output.

The app is free. Codec controls require a separate [Alternative A2DP Driver](https://www.bluetoothgoodies.com/a2dp/) installation and appropriate license. Only version 1.9.0.1 is enabled for writes. This preview is unsigned. To quit, right-click its tray icon. Startup at sign-in can be disabled in the sidebar.

## 使用

- MSI 安装到当前用户目录，在桌面或开始菜单打开。登录后默认在托盘启动，可在左下角关闭。便携版直接运行，开启自启后请保留原路径。
- 左侧列出已配对的经典蓝牙 A2DP 输出设备。首次配对使用 Windows 设置。选中设备后点击立即连接或立即重连，只操作目标立体声音频端点。重连会打断当前音频，不会切换系统默认输出。若失败请使用系统蓝牙设置。窗口打开时约每三秒检查连接状态，新增设备可点刷新。
- 打开“仅显示已连接”筛选设备。点击耳机图片或类型标签，选择 9 种型号示意或 6 种通用造型，以及默认外观或 7 种配色，点完成后按设备保存在本机。自动识别可还原默认外观。右上角地球图标可切换语言。
- 选择设备支持的编码和 LDAC 采样率，点“保存并连接”，播放音乐后核对。也可仅保存偏好。记好原选项，恢复时重新选择并保存。高级设置打开单独安装的驱动配置工具。
- 关闭窗口后留在托盘，右键退出。升级、卸载或移走便携版前请先退出。便携版请先关闭登录启动。卸载不会重置第三方驱动偏好。

## 范围与限制

EC Sound 免费，不捆绑驱动、编码器或授权。使用 Windows 自带驱动时仅提供设备分类、连接状态和系统设置入口。编码功能依赖单独安装并授权的 Alternative A2DP Driver，AAC 等功能取决于授权版本。没有该驱动时本工具不能增加 LDAC 支持。

本预览版仅对 1.9.0.1 开放写入。通过非官方注册表结构读取 Capability、Current、Next，仅在保存时写入所选设备 Next 下的 Codec 和选定的 LdacSamplingFrequency。驱动升级后字段可能变化。当前码率为驱动报告值，音频流未打开时显示横线。未确认的编码不提供切换。蓝牙处于连接状态不等于正在通过 A2DP 播放。未覆盖仅支持 LE Audio 的设备。

目前已验证本机设备枚举、筛选、LDAC 状态读取和隔离的偏好读写，仍需实机确认各编码的重连协商和码率。软件未进行代码签名。无联网遥测。设备类型偏好保存在 HKCU 下的 Software\AuraAudio\Types。

## 构建

Windows x64、.NET 10 SDK、WiX 5.0.2。安装 WiX 后在源码目录运行 PowerShell 脚本。

~~~powershell
dotnet tool install --global wix --version 5.0.2
./build.ps1
~~~

输出为 bin/ECSound.msi 和 bin/Release/net10.0-windows/win-x64/publish/ECSound.exe。运行程序加 --self-test 使用临时 HKCU 子键测试偏好逻辑。--preview --exercise 会在当前目录生成本机界面截图和测试结果，请勿公开带有个人设备名称的截图。

感谢 [OpenA2DP](https://github.com/birdybro/OpenA2DP) 的驱动配置字段研究。界面使用 C# / WPF 开发。音频端点连接使用了 [Bluetooth Audio Switch](https://github.com/chrispoulter/bluetooth-audio-switch) 的 MIT 许可互操作定义，详见 ThirdParty.txt。第三方产品及商标归各自所有者。


## Art / 图标

The 120 transparent PNG assets are generated locally with Blender 5.1 and Cycles. To render all models and finishes from the source directory, run the following command with Blender on PATH. No Blender installation is needed to run EC Sound.

~~~text
blender -b --factory-startup -P render.py -- 0:all 1:all 2:all 3:all 4:all 5:all 6:all 7:all 8:all 9:all 10:all 11:all 12:all 13:all 14:all
~~~

语言表为 Languages.txt，各行按简体中文、英语、印尼语排列。程序沿用旧版注册表名称和仓库地址以便升级。

EC Sound matches device names locally. The illustrations are original approximations, not manufacturer models. Product names identify compatible device families only. Device names can be changed and some model generations look alike. Click the image to override the choice. The animated bars use local output peak levels, with no audio recording.

设备名匹配示例包括 Sony WH-1000XM4 / XM5 / XM6、WF-1000XM5、Apple AirPods / Pro / Max、Bose QC Ultra Earbuds 和 Edifier D32。仅按名称匹配系列，不识别每一代或实际机身颜色。图形为自行建模示意。电平条读取系统输出峰值，不录音。请在安装前退出旧便携版。

