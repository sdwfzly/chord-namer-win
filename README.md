# Chord Namer for Windows

弹奏 MIDI 键盘或点击屏幕琴键，实时查看和弦名称、转位、组成音和匹配音阶。支持 9、11、13 和弦、变化音、斜线和弦与延音踏板。

**[下载 Windows x64 便携版](https://github.com/sdwfzly/chord-namer-win/releases/latest/download/Chord-Namer-Windows-x64.exe)** · [版本记录与校验值](https://github.com/sdwfzly/chord-namer-win/releases) · [macOS 原版](https://github.com/sdwfzly/chord-namer)

![Windows 版识别 C6，五线谱与屏幕钢琴同步高亮，右侧显示 Am7/C 和组成音](screenshots/windows-app.png)

## 快速上手

下载单个 EXE，双击即可离线使用。适用于带 .NET Framework 4.8 或更新版本的 64 位 Windows 10/11。无需安装 Python、Node.js 或开发工具。程序未签名。

- **先试一试**　点「演示和弦」切换 12 组例子。每组都会同步更新大谱表、和弦名和 88 键钢琴。
- **用鼠标选音**　勾选「多选模式」，或按住 Ctrl 或 Shift，再依次点击 C、E、G、A。以 C 为最低音时，主名称是 C6，也可看作 Am7/C。再点一次琴键可取消选中。
- **连接 MIDI**　启动时自动检测输入设备。默认接收全部已打开的端口，也可从右上角选择单个设备。踩住延音踏板后松键，音符会保留到抬起踏板。
- **查看省略音**　打开「显示 no5」，以 C、E、B 为例，和弦名会从 Cmaj7 变为 Cmaj7(no5)。

应用只负责识别和显示，不合成声音。仓库中的 `start.bat` 用于网页版，使用 Windows 桌面版只需上方的 EXE。

## 源码与验证

Windows 版使用 C#、WPF 和 WinMM，基于 [Mac 原生版 9e78f89](https://github.com/sdwfzly/chord-namer/tree/9e78f89/native)。构建时读取 Swift 的和弦、音阶及演示数据，运行时全部资源嵌入 EXE。

在 Windows 上安装 Python 3 和 Pillow 后，在仓库根目录运行以下命令。

```powershell
python windows/build.py
```

生成文件位于 `release/Windows-x64/Chord Namer.exe`。详见 [Windows 源码、构建和测试说明](windows/README.md)。

v1.0.0 通过了从 Swift 移植的 157 项回归和 116 项 Windows 交互与模拟 MIDI 消息测试。按 Swift 同分规则交叉检查 24,576 组低音与音级组合，主名称与有序候选均一致。实体琴键、踏板和热插拔仍需硬件验证。

谱面使用原版 VexFlow 内嵌的 Bravura 字形轮廓，见 [Bravura 许可](vendor/licenses/Bravura.txt) 和 [VexFlow 许可](vendor/vexflow-LICENSE.txt)。
