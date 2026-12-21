# EZ Sound Lab · 蓝牙音频后端实验版

本目录是独立的 A2DP 源端开发项目。仅做离线实验，正式版 MSI 和便携程序都不包含此内核驱动。不要在日用电脑上加载实验驱动。目录通过 Inf2Cat 检查不代表已获签名、通过硬件认证或获得商业授权。

## 构建

使用 Windows x64、PowerShell 7、Visual Studio C++ x64 工具、.NET SDK、Git、Python 3、CMake、FFmpeg。为每次构建指定独立的临时目录。依赖通过 NuGet 和固定的 Git 提交获取。

~~~powershell
$work = Join-Path ([IO.Path]::GetTempPath()) ("EZLab-" + [guid]::NewGuid())
pwsh -File Lab/Build.ps1 -Work $work -VerifyLdac
pwsh -File Lab/Simulate.ps1 -Work $work
~~~

Build 生成 lab-bin 下的 EzA2dp.sys、INF、未签名 CAT 和 EzA2dpSvc.exe。脚本不安装服务，不更改系统启动配置。可选 VerifyLdac 只用于独立解码测试。Simulate 在单独的进程里重定向测试数据目录，仅使用合成 WAV 和模拟链路，不接触实际耳机。检查丢包需查看每种编码的 session 行，编码转储发生在模拟发送之前。

## 实现与边界

- 基于 [ldac-a2dp-windows](https://github.com/yariktop133/ldac-a2dp-windows/tree/b616e01a514af840e99d454051175b4a50518f54) 的 KMDF、ACX、AVDTP、AVRCP、SBC 和 LDAC 代码，保留上游 Apache-2.0 许可与 NOTICE。修改设备匹配、服务名、接口 GUID、协商、配置和编码发送路径。INF 仅匹配本次 WH-1000XM5 的型号硬件 ID，含 AVRCP 子设备。绑定可能改变按键和音量行为。
- AAC 使用 [OpenA2DP](https://github.com/RafiMota/open-a2dp/tree/167ebc0e2c89fec570eec535fefdade72bd9e416) 的 MIT 许可 Media Foundation 适配和 RTP/LATM 代码。EzAac.cpp 处理流式浮点输入、1024 采样帧、MTU 分片和错误。Adapt.py 添加可选 AAC 端点，仅支持 MPEG-4 AAC-LC 双声道、48 kHz、160 kbps。只声明 MPEG-2 AAC 的耳机会退回 SBC。对端不兼容、拒绝配置或驱动模式下编码器初始化失败时请求 SBC。运行中发生编码错误时结束会话，未验证无线恢复。
- 仅当设备服务为 EzA2dp 时读取 ProgramData 下 EzA2dp 的 settings.json 与 status 目录。服务状态超过 5 秒即失效。配置使用独立文件，原驱动不参与。单设备实验，未验证多设备切换。服务安装、访问权限、断电和恢复流程需在隔离测试机审查。
- 实测为离线仿真。协议模拟器验证 AAC 接受、拒绝与回退。编码测试从单独的模拟链路配置开始，使用 997 Hz 合成信号，检查 AAC 的 RTP 序号与时间戳，复原 LATM 并解码。初次 LDAC 仿真出现过丢包，后续三轮未复现。尚未做真实无线音质、长时间丢包、通话、睡眠、热拔插或 WH-1000XM5 按键测试。
- 发布前需在专用环境完成设备验证、内核驱动签名及产品授权核查。参考 [Microsoft 驱动签名](https://learn.microsoft.com/en-us/windows-hardware/drivers/install/kernel-mode-code-signing-policy--windows-vista-and-later-) 和 [Sony LDAC](https://www.sony.net/Products/LDAC/aosp/)。
