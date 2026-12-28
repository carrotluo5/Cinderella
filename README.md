# Cinderella

《白银之城》（*Silver Palace*）PC 端三服管理（国服官服 / 国服 B 服 / 国际服）与多账号切换启动器。

> 本项目基于 **[TalosLauncher](https://github.com/carrotluo5/TalosLauncher)**（Apache-2.0）改造开发。

[下载最新版本](https://github.com/carrotluo5/Cinderella/releases/latest) · [开发文档](docs/DEVELOPMENT.md) · [Apache-2.0](LICENSE) · [NOTICE](NOTICE)

![Cinderella icon](docs/cinderella-icon.png)

## 功能

- **三服管理**：自动识别国服官服、国服 B 服（Bilibili）与国际服客户端，读取本地官方背景图、2:1 轮播横幅与活动公告。
- **直启与官启**：支持免启动器直接启动游戏，也支持一键唤起官方启动器进行更新或修复。
- **多账号切换**：支持官服 / 国际服 HeSDK（DPAPI 保护）与 B 服 `gamecache_17658` 登录态快照备份切换，启动 B 服时自动恢复被系统临时目录清理的默认快照。
- **快捷工具栏**：右侧默认提供官网及主流攻略/地图站入口，支持自定义站点、自动识别网站图标与拖拽排序。
- **游玩统计**：记录今日、本周、本月及累计游玩时长（近 7 / 30 天视图）。
- **软件更新**：可在 **设置 → 关于项目** 中检查更新，默认优先走内置加速镜像（`gh-proxy.com`、`hk.gh-proxy.org`、`gh-proxy.org`、`ghproxy.net`、`ghfast.top`），失败自动回退 GitHub 直连。

## 使用说明

- **系统要求**：Windows 10 22H2+（x64），需安装 [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/#download)。
- **下载**：前往 [Releases](https://github.com/carrotluo5/Cinderella/releases/latest) 下载 `-setup.exe` 安装包（或 `-update.zip` 免安装包）。
- **本地构建**：`powershell -ExecutionPolicy Bypass -File .\scripts\build.ps1`（产物位于仓库内同名目录 `Cinderella\Cinderella.exe`）。

## 致谢与协议

基于 [Apache License 2.0](LICENSE) 开源，第三方声明见 [NOTICE](NOTICE)。

- [TalosLauncher](https://github.com/carrotluo5/TalosLauncher)（直接上游基础）
- [Xel Launcher](https://github.com/lTinchl/Xel-Launcher)（间接上游设计）
- 与《白银之城》官方无关联，相关素材版权归原权利人所有。
