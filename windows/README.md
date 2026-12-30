# Chord Namer 1.0.0 · Windows x64

双击 `release/Windows-x64/Chord Namer.exe`。可以单独复制这个文件，离线运行，无需管理员权限。目标为带 .NET Framework 4.8 或更新版本的 64 位 Windows 10/11。程序使用系统 WPF、WinMM 和中文字体。图标、谱面符号、许可证、识别表与界面均嵌入 EXE。构建产物未签名。

## 使用

- 单击选中一个琴键，再点一次取消。按住 Ctrl 或 Shift 加选，也可以勾选「多选模式」。默认关闭多选和「显示 no5」。
- 「演示和弦」循环显示原版 12 组和弦。「清空」清除屏幕选音和 MIDI 保留音。与 Mac 原版一样，应用显示识别结果，不负责发声。
- 启动时自动检测 MIDI 键盘。右上角可重连或选定输入，默认接收全部已打开端口。每 1.5 秒检查一次设备列表。若驱动被占用，可释放后点连接按钮重试。
- 支持 Note On、Note Off、零力度 Note On、CC64 延音及 CC120/123 清音。各端口和通道独立处理。切换输入时清除旧 MIDI 状态，保留鼠标选音。
- Ctrl+H 最小化，Ctrl+Q 退出。右键单击左上角合成器图标可查看版本及字体许可。

## 实现与边界

依据原仓库 9e78f89 的 `native/Sources` 及 `screenshots/native-app.png`。构建脚本读取 Swift 的 58 个和弦模板、27 个音阶模板、音阶优先顺序、演示数据及两组表格测试。识别、拼写、排版与踏板状态机移植至 C#。应用运行时不读取仓库，也不加载网页。

`View.xaml` 和 `Drawing.cs` 对应原生三栏布局、主题、标题与钢琴。内容区默认宽 1220，有提示时高 604，无提示时高 572。空态保留谱表和两栏占位。小屏可等比缩放，过长候选可滚动。Windows 字体、系统标题栏、密集音符排版与原生 Mac 绘制会有细微差异。

图标来自 `desktop/build/icon-1024.png`。大谱表使用 WPF 直接绘制，`symbols.txt` 是从原版 VexFlow 内嵌 Bravura 提取的七个符号轮廓，许可见 `vendor/licenses/Bravura.txt`。只在更新符号时需要安装 fonttools 和 brotli 并执行 `python windows/glyphs.py`。

## 构建与验证

在仓库根目录执行。仅构建需要 Python 3、Pillow 和 Windows .NET Framework 4.8 编译器。交叉验证另需 Node.js、PowerShell 7。原有 Swift、网页代码和构建流程保持不变。

```powershell
python windows/build.py
python windows/smoke.py
pwsh -NoProfile -File windows/compare.ps1
node test-chords.js
```

`smoke.py` 将单个 EXE 放入带中文和空格的空目录，在独立 Windows 桌面无参数启动、测量并关闭，不切换用户桌面。`compare.ps1` 比对 24,576 种低音与音级组合的主名称及有序候选，使用原仓库 JS 识别器，在内存中采用 Swift 的同分排序，默认不显示 no5。

在 PowerShell 中运行内置检查并导出截图。退出码 0 为通过，1 为断言失败，2 为运行出错。

```powershell
$exe = '.\release\Windows-x64\Chord Namer.exe'
& $exe --selftest --verify=release/Windows-QA/screenshots --report=release/Windows-QA/tests.txt | Out-Null
$LASTEXITCODE
& $exe '--demo=C E G' '--demo2=C E G A' --capture=release/Windows-QA/Windows-C6.png --report=release/Windows-QA/MIDI.txt | Out-Null
```

`--selftest` 运行对应 Swift 的 157 项回归。加 `--verify` 运行 116 项离屏控件、琴键命中和模拟 WinMM 窗口消息检查，含模拟双端口截图。单独 `--capture` 会实际打开本机可用输入端口，以演示音离屏渲染。硬件按键、踏板及热插拔仍需实物验证。
