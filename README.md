# Cinderella

Cinderella 是一款面向《白银之城》（*Silver Palace*）PC 端的双服统一管理与 HeSDK 多账号快照切换启动器。

> **项目来源说明**：本项目基于开源项目 **[TalosLauncher](https://github.com/carrotluo5/TalosLauncher)**（Apache License 2.0）改造开发，复用了其双岛毛玻璃窗口架构、WPF 透明壳与 WebView2 158 防黑边/幽灵窗口守卫、弹窗渐变与 `StageFrost` 局部模糊管线、Pointer Events 拖拽工具管理弹窗以及自更新与发布打包框架，并针对《白银之城》国服/国际服与 HeSDK 重写了客户端发现、动态握手直启、账号快照管理及模板读取逻辑。

[下载最新版本](https://github.com/carrotluo5/Cinderella/releases/latest) · [开发文档](docs/DEVELOPMENT.md) · [Apache-2.0 许可证](LICENSE) · [第三方声明](NOTICE)

- 应用图标与侧栏头像：厄什栗（蓝色助手 / 新任助手形态），大 R 角方形图标（[scripts/build-icon.py](scripts/build-icon.py)）。
- 仓库地址：https://github.com/carrotluo5/Cinderella

![Cinderella icon](docs/cinderella-icon.png)

## 核心特性

- **双服统一管理与官方素材联动**：自动发现本机国服（`SilverPalaceLauncherCN`）与国际服（`SilverPalaceLauncherGlobal`）独立客户端、版本信息（`game.conf.dat` 与热更 `Version.txt`），使用官方《白银之城》图标与 `国服` / `国际` 角标，并直接读取官方启动器本地缓存的 2560×1440 背景图、2:1 轮播横幅、活动/公告列表及社交平台图标。
- **动态握手免启动器直启**：启动时从本机已安装的官方启动器二进制中动态提取唯一 `(key, iv, env)` 参数（**源码不硬编码任何密钥或 IV**），通过共享内存 + AES-192-CBC 握手直启 `SilverPalaceClient-Win64-Shipping.exe`；同时也支持一键唤起官方 `Launcher.exe` 进行游戏更新或校验修复。
- **HeSDK 多账号快照切换**：对 `Saved/HeSDK`（国服）与 `Saved/HeSDKGlobal`（国际服）的 `Data/`（`HeSDK`、`HeSDK.crc`、`.kv_mk.bin` 等）及 `UserData/*.u` 进行原子备份、切换与异常回滚；只读解析脱敏元数据（昵称、渠道、区服 ID、UID 哈希、登录/过期时间），绝不日志输出或持久化明文令牌。
- **安全清缓存以登录新号**：在不调用游戏内「退出登录」（避免服务端注销旧令牌）的前提下，先自动备份当前快照，再安全清空本地登录文件以便登录新账号。
- **仿 `TalosLauncher` 快捷工具栏与管理弹窗**：右侧贴边半透明毛玻璃工具栏按区服展示工具与官方社交入口；点击 `+` 打开「管理与排序快捷工具」弹窗，支持左侧垂直停靠栏 Pointer Events 拖拽排序/拖离移除、自动识别网站标题与图标（favicon / `apple-touch-icon`）、导入本地图标及内置推荐站点卡片。
- **游玩时长统计**：本地原子记录 `playtime.json`（今日 / 本周 / 本月 / 累计与近 7 / 30 天柱状图）。
- **多镜像优先的软件自更新**：内置多个主流 GitHub 加速镜像（默认优先走镜像站，失败自动回退 GitHub 直连），通过 `latest.json`（或 GitHub Releases API 兜底）检查版本，下载更新包后执行字节长度、SHA-256 及逐文件 `ReleaseManifest.json` 校验，再通过独立更新进程原子替换并支持失败回滚。

## 内置更新加速镜像

打开 **设置 → 关于项目 → 启动器更新** 即可手动检查更新或切换线路偏好。默认线路顺序为：

1. `gh-proxy.com`
2. `hk.gh-proxy.org`
3. `gh-proxy.org`
4. `ghproxy.net`
5. `ghfast.top`
6. `GitHub 直连`（兜底）

> 若用户关闭「优先使用内置国内加速镜像」，则会改为优先直连 GitHub，失败后依次回退内置镜像。更新包下载与安装全程受 SHA-256 和逐文件清单校验保护，即使镜像异常或被篡改也会被拒绝并自动切换下一线路。

## 系统要求、安装与发布产物

- **运行环境**：Windows 10 22H2（19045）或更高版本（x64），并安装 [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/#download)。
- **数据隔离**：运行配置、日志、自定义背景与工具图标默认保存在 `%LocalAppData%\Cinderella`（可通过环境变量 `CINDERELLA_CONFIG_DIR` 覆盖隔离）。
- **GitHub Releases 产物**：
  - `Cinderella-<version>-win-x64-setup.exe`：单用户 Inno Setup 安装包（安装至 `%LocalAppData%\Programs\Cinderella`，无需管理员权限，自动检测 WebView2 运行时）。
  - `Cinderella-<version>-win-x64-update.zip`：自包含免安装 / 启动器内自动更新包（含 `Resources/ReleaseManifest.json` 文件清单）。
  - `Cinderella-<version>-win-x64-update.zip.sha256`：更新包 SHA-256 校验文件。
  - `latest.json`：面向镜像站的轻量级版本元数据清单。

## 本地构建与测试

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build.ps1
```

常规构建输出至 `out\Cinderella\Cinderella.exe`；无头冒烟测试可设置 `CINDERELLA_NO_ELEVATE=1`。发布打包与 CI 流程请参阅 [开发文档](docs/DEVELOPMENT.md)。

## 许可证与致谢

- 本项目基于 [Apache License 2.0](LICENSE) 开源，完整的版权与第三方许可说明请参阅 [NOTICE](NOTICE)。
- **[TalosLauncher](https://github.com/carrotluo5/TalosLauncher)**（Copyright 2026 TalosLauncher Contributors，Apache License 2.0）：本项目的直接上游基础与界面/架构来源。
- **[Xel Launcher](https://github.com/lTinchl/Xel-Launcher)**（Copyright 2025 lTinchl，Apache License 2.0）：通过 TalosLauncher 继承的间接上游设计致谢。
- **Inno Setup 简体中文翻译**（Zhenghan Yang (Kira)，源自 [jrsoftware/issrc `is-7_0_2`](https://github.com/jrsoftware/issrc/blob/is-7_0_2/Files/Languages/ChineseSimplified.isl)，Inno Setup License）。

> 本项目为社区维护的第三方开源工具，与《白银之城》官方发行方无官方关联。游戏名称、角色素材与官方资讯版权均归原权利人所有。
