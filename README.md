# CursorFX

跨平台轻量级原生桌面鼠标特效工具，同时提供 **macOS 原生版（Swift）** 与 **Windows 原生版（C# Win32）**。  
通过全透明、完全鼠标穿透的悬浮层呈现优雅克制的动效，**不修改系统文件、无常驻光圈遮挡、静止零重绘、随时可暂停或退出**。

![CursorFX 桌面实景总览：在工作窗口上方叠加幻彩丝绸拖尾、微光星尘与左 / 右键双色玻璃涟漪，右上角常驻菜单栏图标](assets/showcase/hero-overview.png)

---

## 效果预览

### 实时鼠标动效

移动时生成指数收尖的三层流光丝带与四角星芒，左 / 右键点击分别泛起不同配色的双层玻璃涟漪，停下后自动平滑消散并进入零重绘状态。

![CursorFX 实时鼠标动效演示动图：展示流动棱镜丝绸拖尾、星尘粒子、左键与右键不同配色的玻璃点击涟漪以及鼠标静止后的平滑消散](assets/showcase/cursor-effects-demo.gif)

### 6 组内置配色主题

内置多色实时流动渐变与静态质感色板，各主题均已单独调校右键点击对比色，macOS 与 Windows 双端保持一致。

![CursorFX 6 组内置配色主题实景对比：幻彩极光、赛博星云、落日流金、极光冰蓝、曜石暮紫、樱落微粉](assets/showcase/themes-gallery.png)

### 菜单栏轻量化控制与快捷风格

以菜单栏 / 系统托盘常驻，不占用 Dock 与任务栏；支持 `⌘P` 一键暂停、独立组合拖尾 / 星尘 / 涟漪开关、切换 3 种快捷风格与 3 档特效尺寸。

![CursorFX macOS 菜单栏下拉菜单、3 种快捷风格对比与 3 档特效尺寸对比](assets/showcase/menubar-controls.png)

---

## 功能一览（macOS & Windows 双端一致）

- **幻彩丝绸拖尾**：鼠标移动时生成指数收尖的三层流光丝带，停下后自动平滑消散，不影响阅读与点击。
- **幻彩星尘粒子**：随鼠标速度轻盈释放微光圆点与四角星芒，点击时触发柔和星尘扩散。
- **玻璃点击涟漪**：左键与右键点击时分别泛起不同配色的双层玻璃水波纹，兼顾日常手感与录屏演示。
- **桌面宠物 · 小黄鸭（实拍定制绒毛幼鸭 + 百炼 AI 偶尔冒泡）**：基于实拍小黄鸭宝宝 AI 美化绘制的 12 态高清透明精灵（标志性粉嫩小嘴、蒲公英绒毛、头顶小黑点，包含待机、摇摆小碎步、扑腾飞奔、开心蹦跶、小饭盆干饭、翻肚皮打滚、踮脚伸懒腰、招手叽叽、歪头杀萌盯、犯困打哈欠、毛团打盹），**支持直接按住拖拽拎起移动（不抢窗口焦点，对话气泡与空白区完全点击穿透）**，支持**自由散步 / 追随鼠标 / 安静待机（记住停放位置）**、3 档精致尺寸（`56pt` / `74pt` / `96pt`）及**阿里云百炼（DashScope / Qwen）偶尔说话**（默认约 15 分钟结合时间与当前应用说一句俏皮话，未配 Key 时静默使用内置情境语录）。
- **6 组配色主题**：
  - `幻彩极光 · Apple 流动棱镜`（默认，多色实时流动渐变）
  - `赛博星云 · 动态渐变`
  - `落日流金 · 动态渐变`
  - `极光冰蓝` / `曜石暮紫` / `樱落微粉`
- **3 种快捷风格 & 独立开关**：支持「丝绸拖尾 + 微光星尘 + 点击涟漪」「极简丝绸拖尾 + 点击涟漪」「纯微光星尘 + 点击涟漪」，也可逐项自由组合。
- **3 档特效尺寸**：精致小巧（`0.80×`）/ 标准平衡（`1.00×`）/ 醒目大屏（`1.28×`）。
- **多屏与高分屏支持**：原生适配多显示器排列（含负坐标外接屏）与 Retina / Per-Monitor DPI v2 缩放。
- **配置自动持久化**：偏好设置自动保存，下次启动恢复上次状态。

---

## 目录结构

```text
CursorFX/
├── README.md                    # 项目总览与使用说明文档
├── .gitignore                   # 忽略本地编译产物与系统文件
├── assets/
│   ├── pet/                     # 双端共享的 12 姿态绒毛小黄鸭高清透明 PNG 精灵图
│   │   ├── idle.png / walk1.png / walk2.png / run.png
│   │   ├── happy.png / eat.png / roll.png / stretch.png
│   │   └── bark.png / curious.png / yawn.png / sleep.png
│   └── showcase/                # README 展示图与动效演示 GIF
│       ├── hero-overview.png
│       ├── cursor-effects-demo.gif
│       ├── themes-gallery.png
│       └── menubar-controls.png
├── macos/                       # macOS 原生版（Swift / AppKit / QuartzCore）
│   ├── Sources/
│   │   ├── main.swift           # 应用入口（.accessory 菜单栏模式，不占 Dock）
│   │   ├── Models.swift         # 主题色板、预设风格、桌宠与发言频次配置持久化
│   │   ├── OverlayView.swift    # GPU CAShapeLayer 对象池与三项动效渲染同步
│   │   ├── PetAgent.swift       # 阿里云百炼（DashScope）异步客户端与情境语录兜底
│   │   ├── PetController.swift  # 小黄鸭 100% 鼠标穿透悬浮窗、全自动状态机与气泡渲染
│   │   └── AppController.swift  # 多屏透明穿透窗、60fps 循环、点击监听与菜单栏 UI
│   ├── build.sh                 # 一键编译、拷贝桌宠素材、打包 .app 与本地签名脚本
│   └── CursorFX.app             # 编译产物（运行 build.sh 生成）
└── windows/                     # Windows 原生版（C# / WinForms / Win32 Layered Window）
    ├── Sources/
    │   ├── Program.cs           # 应用入口、Per-Monitor DPI v2 感知与单实例互斥锁
    │   ├── Models.cs            # 同款主题色板、预设风格、桌宠与发言频次 INI 存储
    │   ├── NativeMethods.cs     # Win32 P/Invoke（UpdateLayeredWindow / 前台窗口与光标）
    │   ├── OverlayForm.cs       # 动态紧凑包围盒每像素 Alpha 穿透悬浮窗口
    │   ├── PetAgent.cs          # 阿里云百炼（DashScope）零依赖异步客户端与语录兜底
    │   ├── PetForm.cs           # 小黄鸭 100% 鼠标穿透透明悬浮窗（内嵌精灵资源）
    │   └── TrayAppContext.cs    # 60fps 循环、系统托盘菜单与一键开机自启
    ├── CursorFX.csproj          # 可选 .NET 8 项目文件（自动内嵌 assets/pet/*.png）
    └── build.bat                # 零依赖一键编译脚本（生成单文件 CursorFX.exe）
```

---

## 快速开始

### macOS 版

**环境要求**：macOS 13.0+（已在 macOS 15.5 验证），系统自带 `swiftc`。

```bash
cd macos
chmod +x build.sh
./build.sh
open ./CursorFX.app
```

- **控制方式**：点击屏幕右上角菜单栏星光图标 **`✨`**，可暂停/开启（`⌘P`）、切换配色/风格/尺寸、跳转系统指针外观设置或退出（`⌘Q`）。
- **开机自启**：打开 **系统设置 → 通用 → 登录项与扩展**，将 `macos/CursorFX.app` 添加到「登录时打开」。
- **修改代码热更新**：
  ```bash
  ./build.sh && (pkill -x CursorFX || true) && open ./CursorFX.app
  ```

---

### Windows 版

**环境要求**：Windows 10 / Windows 11。无需额外安装 SDK——脚本会优先使用 `.NET 8 SDK`（如已安装），否则自动调用 Windows 内置 `.NET Framework 4.x` 的 `csc.exe` 零依赖编译。

将整个 `CursorFX/` 目录（包含 `windows/` 与共享的 `assets/pet/`）复制到 Windows 电脑后，双击或命令行运行：

```bat
cd windows
build.bat
```

编译完成后会在 `windows/` 目录生成自包含精灵资源的**单文件绿色版 `CursorFX.exe`**，双击运行：
- **左键单击**右下角系统托盘星光图标：一键暂停 / 开启特效；
- **右键单击**托盘图标：切换动态配色、快捷风格、独立开关特效、调整尺寸、一键开关 **开机自动启动**（写入当前用户注册表 `HKCU\...\Run`）、跳转 Windows 指针设置或退出；
- 配置文件自动保存在 `%APPDATA%\CursorFX\settings.ini`。

---

## 双端架构对比

| 模块 | macOS 版 (`macos/`) | Windows 版 (`windows/`) |
|---|---|---|
| 语言与框架 | Swift + AppKit + QuartzCore | C# + WinForms + Win32 GDI+ |
| 鼠标穿透层 | `NSWindow`（`ignoresMouseEvents = true`, `.screenSaver`） | `WS_EX_LAYERED \| WS_EX_TRANSPARENT \| WS_EX_TOPMOST \| WS_EX_NOACTIVATE` |
| 渲染策略 | 预分配 GPU `CAShapeLayer` 对象池 | 动态紧凑包围盒 + `Format32bppPArgb` + `UpdateLayeredWindow` |
| 空闲优化 | 动效全部消散后自动跳过重绘 | 动效全部消散后置为 1×1 空画布，静止 0 重绘 |
| 全局鼠标/点击 | `NSEvent` + `CGEventSource.buttonState` | `GetCursorPos` + `GetAsyncKeyState`（无需管理员权限） |
| 配置持久化 | `UserDefaults`（`cursorfx.*`） | `%APPDATA%\CursorFX\settings.ini` |

---

## 自定义开发参考

两端的模块划分与参数命名保持高度对称，便于同步修改：

- **新增或修改配色**：
  - macOS：`macos/Sources/Models.swift` → `FXTheme.palette`
  - Windows：`windows/Sources/Models.cs` → `FXThemeHelper.GetPalette`
- **调整拖尾时长与粗细**：
  - 拖尾存活时间：`maxTrailAge`（默认 `0.24` 秒）
  - 线宽与渐细曲线：`OverlayView.swift` 的 `syncTrail` / `OverlayForm.cs` 的 `DrawTrail`
- **调整星尘发射频率与数量上限**：
  - 移动距离阈值（默认 `> 7.0`）与上限（默认 `36`）：`AppController.swift` 的 `tick()` / `TrayAppContext.cs` 的 `OnTick`
- **自定义指针本体外观**：
  - macOS：系统设置 → 辅助功能 → 显示 → 指针（可改颜色与大小）；如需替换非箭头造型可配合开源工具 Mousecape 使用。
  - Windows：系统设置 → 辅助功能 → 鼠标指针和触控，或直接加载自定义 `.cur` / `.ani` 动态光标包。
