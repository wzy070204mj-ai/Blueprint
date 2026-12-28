<div align="center">

![Blueprint · Windows 11 桌面增强套件](banner.svg)

**[下载 Windows 安装包 · 1.1.0](https://github.com/wzy070204mj-ai/Blueprint/releases/download/v1.1.0/Blueprint-Setup-1.1.0.exe)**　 ·　 [所有版本](https://github.com/wzy070204mj-ai/Blueprint/releases)　 ·　 [反馈问题](https://github.com/wzy070204mj-ai/Blueprint/issues)

Windows 11 x64　 /　 官方安装包永久免费　 /　 [GPL-3.0-only](LICENSE)

</div>

## 从清晨到深夜

让「蓝星」对准东亚，傍晚看城市灯火亮起。想提前过节，可以在「雨都」打开春节烟花，或在「雪境」点亮圣诞彩灯。打开控制中心，就能按自己的习惯组合桌面。

| 使用时刻 | 可以做什么 |
| :--- | :--- |
| **收到消息** | 灵动岛展开通知、滚动长文本，点右侧圆圈回看历史。也可控制媒体播放、查看提醒。 |
| **打开应用** | 在 Dock 启动应用、找回最小化窗口或切换常用控制项。语音入口可调用本机客户端。 |
| **等待任务** | Blueprint Pulse 汇总本地 AI 工具的任务进展，完成后可跳回工作区，五分钟后自动收起。 |
| **整理桌面** | 拖入暂存岛，记下待办与闹钟，在侧边控制舱和设备中心查看常用设置与连接状态。 |
| **换个氛围** | 选择动态壁纸、时钟、天气与环境光，或让 Q 版桌宠在 Dock 上散步。 |

## 安装与使用

1. 下载上方的 **Blueprint-Setup-1.1.0.exe**（约 267 MiB）。安装包尚未签名，可在[发布页](https://github.com/wzy070204mj-ai/Blueprint/releases/tag/v1.1.0)核对 SHA-256。
2. 在 Windows 11 x64 上运行安装包。动态壁纸需要 Microsoft Edge WebView2 Runtime。
3. 打开 Blueprint 控制中心，选择壁纸与常驻组件。灵动岛和任务浮窗可分别设为仅桌面显示或跨应用显示。

> **数据与权限**　任务浮窗会读取支持的本地工具记录。天气查询需要联网。启用云端语音、桌宠对话或屏幕感知时，音频、文字或屏幕内容可能发送至配置的服务。请自行配置客户端与密钥，第三方服务可能收费。反馈问题时请隐去个人信息。

## 从源码构建

源码对应 1.1.0 的公开整理版。构建路径改为相对路径，已移除本机标识。主程序使用 C# / WPF，动态壁纸使用 WebView2 与 WebGL，Pulse 使用 Python 3.11。

在 Windows 11 x64 准备 .NET Framework 4.8、Windows PowerShell 和 64 位 Python 3.11。要构建完整套件，请先在干净环境安装 1.1.0，提供 WebView2 程序集、桌宠模型、壁纸纹理、图标和离线语音资源。只编译控制中心和灵动岛可省略安装步骤，执行第一行即可。

~~~powershell
powershell -NoProfile -File .\blueprint\Build-Blueprint.ps1
powershell -NoProfile -File .\blueprint\Build-Blueprint.ps1 -Component All
powershell -NoProfile -File .\blueprint\Pet\Build-Pet.ps1 -Output .\pet-build
py -3.11 -m pip install PyInstaller PySide6 zstandard
Push-Location .\blueprint
py -3.11 -m PyInstaller --noconfirm BluePulse.spec
Pop-Location
powershell -NoProfile -File .\blueprint\release\Pack-Blueprint.ps1
~~~

构建脚本默认将主程序写到独立临时目录。完整打包输出位于 `blueprint/release/out`。请在干净环境中打包，发布前检查资源目录，不要提交用户配置、API 密钥、任务记录或截图。

- [主程序与壁纸](blueprint) · [灵动岛与语音](voice) · [桌宠](blueprint/Pet) · [打包工具](blueprint/release)
- 代码采用 [GNU GPL 第 3 版，仅此版本](LICENSE)（SPDX 标识为 GPL-3.0-only）。第三方依赖、模型、图像和品牌素材保留各自许可。仓库不包含私人配置、桌宠原画、模型权重或完整壁纸贴图。
