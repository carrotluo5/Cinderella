# DESIGN.md — Cinderella 设计覆盖规范

> 本文件是 `Cinderella` 的产品层设计覆写规范，**基础几何、WebView2 护栏、排版阶梯、共享组件与动效时序以 [`LauncherKit` 底座 `DESIGN.md`](E:/Agent项目/LauncherKit/DESIGN.md)（同步后见 `shared/launcher-kit/DESIGN.md`）为唯一权威来源**。

---

## 0. WebView2 硬护栏速查（最高优先级）

- **视口锁定**：WebView2 画布 `1280×740`（`MainWindow` `1304×764`），双岛裁剪 `Rect(12, 12, 94, 716)` + `Rect(116, 12, 1152, 716)`；禁用移动端响应式改造。
- **零 `backdrop-filter` / `backdrop-blur`**：`frontend/src` 严禁实时背景模糊（由 `shared/launcher-kit/scripts/check-no-backdrop-filter.ps1` 拦截）；局部磨砂一律走 `StageFrost` + `<FrostLayer />` 或实色/半透底。
- **模态同步**：单一 `ModalHost`（`z-50`）内 `ModalBackdrop`（45% 黑，200ms cubic-out）与 `ModalShell` 同级渲染，同步 WPF `OuterGlassDimmer`；模糊仅施加于 `inert` 主界面岛内。
- **拖拽与 Portal**：严禁 HTML5 `draggable`；使用 Pointer Events，右键菜单与拖拽幽灵必须 `createPortal` 到 `document.body`。
- **底座只读**：严禁直接编辑 `shared/launcher-kit`；修改共享样式需先经审核在 `E:\Agent项目\LauncherKit` 执行。
- **隐私展示底线**：任何界面、提示、副标题或日志面板**禁止**展示明文 `ChannelToken`、`HeiToken` 或原始 `SdkUid`（仅显示脱敏账号、区服与 UID 哈希摘要）。

---

## 1. 产品主题色板（覆盖底座变量）

来源：[`frontend/src/index.css`](frontend/src/index.css) 与 [`frontend/src/theme/serverThemes.ts`](frontend/src/theme/serverThemes.ts)。

### 1.1 表面与弹窗覆写

```css
--surface-glass: rgba(24, 23, 28, 0.62);
--surface-glass-hover: rgba(52, 54, 66, 0.82);
--dialog-bg: rgb(24 26 34 / 97%);
--dialog-border: rgb(255 255 255 / 8%);
```

### 1.2 区服强调色预设

| 预设（默认映射） | `--accent` | `--accent-hover` | `--accent-pressed` | `--accent-fg` | `--accent-glow` | `badgeText` |
| --- | --- | --- | --- | --- | --- | --- |
| **Azure（官服 / 默认）** | `#84BDF7` | `#9DCEFA` | `#67A3E0` | `#0B1524` | `rgba(132, 189, 247, 0.34)` | `#B8D9FC` |
| **Champagne（国际服）** | `#E8D5A3` | `#F2E4BD` | `#CFB982` | `#14120C` | `rgba(232, 213, 163, 0.34)` | `#F2E4BD` |
| **Sakura（B 服）** | `#FB7299` | `#FF88AA` | `#E35B82` | `#16090D` | `rgba(251, 114, 153, 0.34)` | `#FFD0DE` |

> 三套主题均为中高明度强调色，按钮与徽标文字统一使用深色 `--accent-fg`，保持高对比度。`Sakura` 当前仅在「跟随当前区服」且选中 B 服时自动生效，设置页仅提供 `Azure` / `Champagne` 两个固定覆写项。

---

## 2. 主舞台与模块清单

| 区域 | 组件 / 文件 | 职责与视觉要点 |
| --- | --- | --- |
| 左岛 | `GameSidebar` | 区服入口列表 + 底部 `SidebarBottomButton` |
| 顶部左 | `TitleBar`（区服信息胶囊） | 区服徽标、游戏标题（`白银之城` / `Silver Palace`）、版本号或「未绑定目录」提醒、启动模式标签（`直启` / `官启`）、刷新按钮 |
| 顶部右 | `TitleBar` | `UpdateAvailablePill`（有更新时）、`PlaytimePill`、设置、最小化、关闭（统一 `h-9`） |
| 右侧栏 | `QuickToolRail` | 区服快捷工具外链、工具管理与常用操作 |
| 底部左 | `NoticePanel` | 官方公告轮播与列表，复用 `@launcher-kit/ui` `NoticePanel` + `FrostLayer` |
| 底部右 | `LaunchCommandBar` | 账号管理入口、可切换账号选择器、主启动胶囊（开始游戏 / 停止游戏 / 绑定目录启动）与操作菜单 |
| 弹层 | `ModalHost` | 直接挂载的 5 个核心业务弹窗（`AccountManagerModal`、`ServerSettingsModal`、`GlobalSettingsModal`、`PlaytimeModal`、`ManageToolsModal`） |

### 弹窗清单

- **全局设置（`GlobalSettingsModal`，4 标签）**：常规设置、视觉与外观、运行日志、关于项目
- **账号管理（`AccountManagerModal`）**：本地 HeSDK 登录态实时检测、脱敏缓存列表、槽位增删改与默认/启用切换（复用 `AccountAddBar` / `AccountSlotRow`）
- **其他弹窗**：`ServerSettingsModal`（目录与启动模式）、`ManageToolsModal`、`PlaytimeModal`

---

## 3. 预览与验收流程

1. **浏览器快速截图（搭配 `oil-ui`）**：
   ```powershell
   # 在 frontend/ 启动预览
   npm.cmd run dev
   # 浏览器预览视口 1304x764（含外圈 12px 代理框，内部双岛精确对应原生 WebView2 1280x740）
   node "C:\Users\carro\.gemini\config\skills\oil-ui\scripts\shoot.mjs" http://127.0.0.1:5173 --size 1304x764 --out <tempDir>
   ```
2. **护栏校验与前端检查**：
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\shared\launcher-kit\scripts\check-no-backdrop-filter.ps1 -Paths frontend/src
   ```
   - 构建与测试遵循仓库 `scripts/` 流程（本地输出至 gitignored `Cinderella\Cinderella.exe`，不触碰用户安装目录 `D:\Software\GameTools\Cinderella`，不保留 `src\Cinderella.Host\bin\`）。
   - 涉及 UI 视觉变更时，最终需启动真机窗口确认透明外框、`OuterGlassDimmer` 200ms 过渡与双岛裁剪边缘无黑边或瓦片接缝。
