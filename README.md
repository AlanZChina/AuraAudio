# EZSOUND · EZTECH

**Windows 蓝牙音频控制中心 / Bluetooth audio for Windows**  
Windows 11 x64 · 简体中文 / English / Bahasa Indonesia · 免费开源 / Free and open source · GPL-3.0-only

[MSI 安装版 / Installer](https://github.com/AlanZChina/AuraAudio/releases/latest/download/EZSound.msi) · [便携版 / Portable](https://github.com/AlanZChina/AuraAudio/releases/latest/download/EZSound.exe)

<img src="Icons/xm5-0.png" width="130" alt="Headphones"> <img src="Icons/pro-0.png" width="130" alt="In-ear"> <img src="Icons/wf5-0.png" width="130" alt="Buds"> <img src="Icons/hooks-4.png" width="130" alt="Ear hooks"> <img src="Icons/d32-0.png" width="130" alt="Speaker">

## Driver manager · 0.8.2

- 「已安装」列出当前耳机可用的 Windows 与 Alternative A2DP 驱动。点击「应用」并确认 Windows 管理员提示后切换。播放会短暂中断，切换后可能需要重连。
- 「在线获取」提供第三方官网和 GitHub 链接。仅两款可选辅助程序使用 WinGet 安装。StereoKeeper 可在通话后恢复立体声，AudioPlaybackConnector 可让电脑接收手机音频。两者均不提供 LDAC。测试签名驱动仅供查看。
- 「蓝牙硬件」只列出当前蓝牙控制器。选择另一只兼容的 BTHUSB 适配器后可申请管理员权限切换。原适配器将保持禁用，拔掉新适配器前请切回原适配器。切换会断开蓝牙键鼠和耳机，须准备非蓝牙输入设备。失败时程序尝试恢复，双硬件实测待完成。
- 点击正在播放，按 K 或点「K歌模式」查看逐行同步歌词。点左上角主题名在琥珀、星海、晚樱和极光之间切换。点击唱片切换动效。LRCLIB 结果按清理后的歌名、歌手匹配，已知时长允许相差 3 秒。也可导入本地 LRC。此功能不消除人声或录音。


- Windows 自带 A2DP 自动协商编码。可查看默认输出、检测信号和向选中的耳机发送半秒轻声测试音。应用无法从系统确认实际编码时显示横线。不会更改默认输出。
- 使用 Alternative A2DP 时，AAC 由驱动设置管理。EZSOUND 不再直接写入此驱动的 AAC 偏好。重连后分开检查端点、驱动编码、码率和电平。电脑端有信号仍需本人确认耳机有声。
- 点「驱动管理」查看所选耳机的驱动。需要增强功能时可访问 [第三方官网](https://www.bluetoothgoodies.com/a2dp/download/)，授权另计。当前仅对 1.9.0.1 开放部分编码写入。
- [独立驱动实验](Lab/README.md) 已暂停。应用不再连接实验服务，安装包不包含驱动。

Windows selects codecs automatically with its inbox driver. Test audio sends a short, quiet tone only to the selected endpoint. Signal detection cannot prove the headphones produced sound. Use the official driver settings for Alternative A2DP AAC. The experimental driver is excluded from all app packages.

## Windows Bluetooth audio

EZSOUND is a free Windows audio control app, not a driver or codec license. Open Bluetooth hardware to see the controller version, driver version and codec information when available. A Bluetooth version alone does not determine codec support. Click Now Playing to control the Windows media session and load a local timed LRC file. Effects use short in-memory WASAPI output samples. Audio stays in memory. Auto lyrics is on by default in the music view. It sends the track title and artist to [LRCLIB](https://lrclib.net/docs). Turn it off in the player for local LRC only. Sound settings adjusts device volume. The five-band EQ applies to local file previews on the default output and can export Equalizer APO settings. Use F11 or Esc to switch full screen. A player must publish metadata and commands to Windows.

## Quick start

Install the MSI or run the portable EXE. The installer replaces Aura Audio 0.2, EC Sound 0.3 or EZSOUND 0.4. Quit any portable copy separately. The app follows your system language by default. Use the globe menu to switch languages. Select a paired classic Bluetooth audio device, click its picture and choose a design and finish. Reconnecting temporarily interrupts audio. EZSOUND does not switch the Windows default output.

Bluetooth hardware can switch compatible BTHUSB adapters with administrator approval. Bluetooth input and audio will disconnect. Keep a non-Bluetooth input available. Switch back before unplugging the new adapter. Dual-adapter hardware verification is pending. Use Installed to switch the selected headset between compatible installed drivers. Switching requires Windows approval and can interrupt playback. Get online links to third-party projects and offers two optional WinGet utilities. In the player press K to show timed lyrics. The app is free. Codec controls require a separate [Alternative A2DP Driver](https://www.bluetoothgoodies.com/a2dp/) installation and appropriate license. Only version 1.9.0.1 is enabled for writes. This preview is unsigned. To quit, right-click its tray icon. Startup at sign-in can be disabled in the sidebar.

## 使用

- 默认跟随系统，也可在顶部外观菜单锁定白天或夜间模式。播放页拥有独立配色。钢琴效果按频段驱动，不进行乐谱识别。

- 左侧蓝牙硬件显示系统报告的 HCI、LMP 与驱动版本。蓝牙版本与音频编码分开显示。独立 USB 发射器及部分多适配器系统可能无法提供完整信息。
- 默认颜色的设备图可随鼠标水平移动查看不同角度。点击图片可选款式和颜色。
- 点击正在播放进入音乐页。点击刷新左边的全屏按钮、设备卡片左侧文字区或按 F11 可直接全屏。点击画面切换频谱、流光、气泡、光环、钢琴。F11 切换全屏，Esc 返回。媒体信息及可用按键取决于 Windows 当前媒体会话，不一定是当前选中设备发出的声音。
- 可载入本地 UTF-8 LRC 时间轴歌词，切换歌曲后清除。同步依赖播放器报告进度。可视化在内存分析设备输出，断开时可回退到系统默认输出。最小化时停止采样，不保存音频。
- 播放页默认开启自动歌词，会把歌名和歌手发送至 [LRCLIB](https://lrclib.net/docs)，按时长辅助筛选。缺失或匹配失败时保持空白。关闭自动歌词即可仅用本地文件。
- 声音设置可调所选设备音量。点击“保存音效”按设备保存五段均衡器，点“完成”也会自动保存。试听时可切换“对比原声”，对比开关不写入曲线。均衡器仅限本地文件试听，走默认输出。可导出 Equalizer APO 配置文本。不会自动更改系统均衡器或其他应用的音色。


- MSI 安装到当前用户目录，在桌面或开始菜单打开。登录后默认在托盘启动，可在左下角关闭。便携版直接运行，开启自启后请保留原路径。
- 左侧列出已配对的经典蓝牙 A2DP 输出设备。首次配对使用 Windows 设置。选中设备后点击立即连接或立即重连，只操作目标立体声音频端点。重连会打断当前音频，不会切换系统默认输出。若失败请使用系统蓝牙设置。窗口打开时约每三秒检查连接状态，新增设备可点刷新。
- 打开“仅显示已连接”筛选设备。点击耳机图片或类型标签，选择 15 种型号示意或 6 种通用造型，以及默认外观或 7 种配色，点完成后按设备保存在本机。自动识别可还原默认外观。右上角地球图标可切换语言。
- 选择设备支持的编码和 LDAC 采样率，点“保存并连接”，播放音乐后核对。也可仅保存偏好。记好原选项，恢复时重新选择并保存。驱动设置打开单独安装的驱动配置工具。
- 关闭窗口时最小化，右键退出。升级、卸载或移走便携版前请先退出。便携版请先关闭登录启动。卸载不会重置第三方驱动偏好。

## 范围与限制

EZSOUND 免费，不捆绑驱动、编码器或授权。使用 Windows 自带驱动时仍可查看设备、控制媒体并使用可视化，编码切换不可用。编码功能依赖单独安装并授权的 Alternative A2DP Driver，AAC 等功能取决于授权版本。没有该驱动时本工具不能增加 LDAC 支持。

本预览版仅对 1.9.0.1 开放写入。通过非官方注册表结构读取 Capability、Current、Next，仅在保存时写入所选设备 Next 下的 Codec 和选定的 LdacSamplingFrequency。驱动升级后字段可能变化。当前码率为驱动报告值，音频流未打开时显示横线。未确认的编码不提供切换。蓝牙处于连接状态不等于正在通过 A2DP 播放。未覆盖仅支持 LE Audio 的设备。

目前已验证本机设备枚举、筛选、LDAC 状态读取和隔离的偏好读写，仍需实机确认各编码的重连协商和码率。软件未进行代码签名。无联网遥测。设备类型偏好保存在 HKCU 下的 Software\AuraAudio\Types。

## 构建

Windows x64、.NET 10 SDK、WiX 5.0.2。安装 WiX 后在源码目录运行 PowerShell 脚本。

~~~powershell
dotnet tool install --global wix --version 5.0.2
./build.ps1
~~~

输出为 bin/EZSound.msi 和 bin/Release/net10.0-windows10.0.19041.0/win-x64/publish/EZSound.exe。运行程序加 --self-test 使用临时 HKCU 子键测试偏好逻辑。--preview --exercise 会在当前目录生成本机界面截图和测试结果，请勿公开带有个人设备名称的截图。

感谢 [OpenA2DP](https://github.com/birdybro/OpenA2DP) 的驱动配置字段研究。界面使用 C# / WPF 开发。音频端点连接使用了 [Bluetooth Audio Switch](https://github.com/chrispoulter/bluetooth-audio-switch) 的 MIT 许可互操作定义，详见 ThirdParty.txt。第三方产品及商标归各自所有者。


## Art / 图标

The 168 transparent PNG stills and 273 turntable frames are generated locally with Blender 5.1 and Cycles. To render all models and finishes from the source directory, run the following command with Blender on PATH. No Blender installation is needed to run EZSOUND.

~~~text
blender -b --factory-startup -P render.py -- 0:all 1:all 2:all 3:all 4:all 5:all 6:all 7:all 8:all 9:all 10:all 11:all 12:all 13:all 14:all 15:all 16:all 17:all 18:all 19:all 20:all
~~~

语言表为 Languages.txt，各行按简体中文、英语、印尼语排列。程序沿用旧版注册表名称和仓库地址以便升级。

EZSOUND matches device names locally. The illustrations are original approximations, not manufacturer models. Product names identify compatible device families only. Device names can be changed and some model generations look alike. Click the image to override the choice. The animated bars use local output spectra or peak levels, with no audio recording.

设备名匹配示例包括 Sony WH-1000XM4 / XM5 / XM6、WF-1000XM4 / XM5、WH-CH720N、WH-CH520、LinkBuds、OpenRun、Beats Studio Pro、Apple AirPods / Pro / Max、Bose QC Ultra Earbuds 和 Edifier D32。仅按名称匹配系列，不识别每一代或实际机身颜色。图形为自行建模示意。电平条读取本地输出频谱或峰值，不录音。请在安装前退出旧便携版。


For turntable frames use the same command with spin in place of all. FFT uses NAudio.Core under the MIT license.
