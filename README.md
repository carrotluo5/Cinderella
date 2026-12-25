# Cinderella

《白银之城》（*Silver Palace*）PC 端双服统一管理与 HeSDK 多账号快照切换启动器。

- 图标与侧边栏头像：厄什栗（蓝色助手 / 新任助手形态）
- 仓库地址：https://github.com/carrotluo5/Cinderella

![Cinderella icon](docs/cinderella-icon.png)

## 核心特性
- **双服统一管理**：自动发现本机国服（`SilverPalaceLauncherCN`）与国际服（`SilverPalaceLauncherGlobal`）独立客户端、版本信息（`game.conf.dat` 与热更 `Version.txt`），并直接读取本机官方启动器缓存的背景图、轮播、活动与公告。
- **动态握手免启动器直启**：启动时从本机已安装的官方启动器二进制中动态提取唯一 `(key, iv, env)` 参数（**源码不硬编码任何密钥或 IV**），通过共享内存 + AES-192-CBC 握手直启 `SilverPalaceClient-Win64-Shipping.exe`，也支持随时回退唤起官方 `Launcher.exe` 更新或修复游戏。
- **HeSDK 多账号快照切换**：对 `Saved/HeSDK`（国服）与 `Saved/HeSDKGlobal`（国际服）的 `Data/`（`HeSDK`、`HeSDK.crc`、`.kv_mk.bin` 等）及 `UserData/*.u` 进行原子备份、切换与异常回滚；只读解析脱敏元数据（昵称、渠道、区服 ID、UID 哈希、登录/过期时间），绝不输出或持久化明文令牌。
- **安全清缓存以登录新号**：在不调用游戏内「退出登录」（以免服务端注销旧令牌）的前提下，先自动备份当前快照，再安全清空本地登录文件以便登录新账号。
- **游玩时长统计 & 快捷工具栏**：本地原子记录 `playtime.json`（今日 / 本周 / 本月 / 累计与近 7/30 天柱状图）；支持自定义快捷链接与 Pointer Events 拖拽排序。

## 目录与数据隔离
- 程序运行数据：`%LocalAppData%\Cinderella`（可通过环境变量 `CINDERELLA_CONFIG_DIR` 覆盖隔离）。
- 图标生成脚本：[scripts/build-icon.py](scripts/build-icon.py)。

## 构建与测试
```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build.ps1
```
产物默认输出至 `out\Cinderella\Cinderella.exe`。无头冒烟测试可设置 `CINDERELLA_NO_ELEVATE=1`。
