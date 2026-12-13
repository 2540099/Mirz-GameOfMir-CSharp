# GameOfMir C#（Mir2 服务端 / 客户端 C# 重实现）

传奇 2（Mir2）服务端与客户端的 C# 重写工程：客户端基于 MonoGame，服务端拆成分散的多进程（DB / 登录 / 网关 / 世界 / 日志 / 控制台），协议按 `Grobal2.pas` 逐值对齐。

> **重要声明（请先读）**
> 1. 本仓库**不包含任何官方或第三方游戏素材**（WIL/WIX/MTEX、地图、音效、字体、DB 数据），运行需自备合法来源的素材。
> 2. 本项目仅用于**学习与研究** Mir2 的协议、数据结构与渲染实现，与 WeMade / Actoz / 盛趣及任何官方运营方无关，未获其授权。
> 3. 请勿将本项目用于商业运营或任何侵犯他人权利的行为；由此产生的法律责任由使用者自负。
> 4. 仓库内不含密钥、账号、真实服务器地址；示例 IP 均为文档保留地址（203.0.113.0/24、127.0.0.1）。

## 组成

| 目录 | 产物 | 作用 |
|---|---|---|
| `Client/MirClient` | `MirClient.exe` | MonoGame 客户端（渲染 / UI / 网络 / 素材） |
| `Mir200` | `M2Server.exe` | 世界服务器（角色、怪物、NPC、魔法、行会、任务） |
| `DBsrv200` | `DBServer.exe` | 角色数据库服务 |
| `Logsrv` | `LoginSrv.exe` | 账号登录服务 |
| `LoginGate` | `LoginGate.exe` | 登录网关 |
| `SelGate` | `SelGate.exe` | 选角网关 |
| `RunGate` | `RunGate.exe` | 游戏网关（转发玩家连接） |
| `LogDataSrv` | `LogDataServer.exe` | 日志采集（UDP） |
| `MirConsole` | `MirConsole.exe` | 服务器控制台 |
| `WebAdmin` | — | 运营后台页面（单文件 HTML） |

## 技术栈

- .NET 9（`net9.0-windows`），C# 12
- 客户端：`MonoGame.Framework.DesktopGL 3.8.*`（SDL2 + OpenGL）、`FontStashSharp.MonoGame`
- 服务端：纯 BCL + 少量 WinForms（窗体与 VCL 控件布局 1:1 对齐）
- 通信：自定义 TCP（`#...#!` 信封 + 6bit 编码），协议号逐条对照 `Grobal2.pas`

## 构建

```bat
:: 全部（产物落在 Release\）
build_tools.bat all

:: 单个
build_tools.bat m2server
build_tools.bat dbsrv
```

或直接用 SDK：

```bat
dotnet publish Mir200\Mir200.csproj -c Release -r win-x86 --self-contained false ^
  /p:PublishSingleFile=true /p:DebugType=none /p:DebugSymbols=false -o Release
```

`build_tools.bat` 使用脚本自身目录作为根（`%~dp0`），不再依赖固定盘符。

## 运行需要自备的东西

| 类别 | 位置 | 说明 |
|---|---|---|
| 素材库 | `Data\`（WIL / MTEX） | 客户端渲染所需，版权归原权利人，不入库 |
| 地图 | `Map\`（`.map` / `.fire`） | 同上 |
| 配置 | 各服务目录下 `*.ini` | 端口、服务器地址、路径；参考仓库内示例，按环境改写 |
| 密钥环 | `firekeyring.json` | 仅当使用加密 `.fire` 时需要；客户端与服务端必须同一份，**不要提交** |

## 目录约定

```
Client/MirClient/       客户端（Game1 主循环、UiPanel、WilLibrary、MirSocket）
Mir200/                 世界服（ObjBase/ObjMon/ObjNpc/UsrEngn/Magic/Mission/RunSock…）
DBsrv200/               数据库服
Logsrv/ LoginGate/ SelGate/ RunGate/   登录链路与网关
LogDataSrv/ MirConsole/ WebAdmin/      运维侧
```

## 已知限制

- 只实现 Mir2 主链路，Mir3 相关分支为可选兼容层（`ClientConfig.AllowMir3MapAndWil`）。
- 部分窗体是"控件坐标硬编码"的 VCL 复刻，跨 DPI 表现与原版一致但不可自适应缩放。
- 地图/素材格式解析自行实现，未覆盖全部历史版本。
- 未提供开箱即用的完整服务端配置，需按自己的环境拼装。

## 许可

见 `LICENSE`。代码部分默认 MIT；素材、商标与游戏内容权利归各自所有者，不在本许可范围内。
