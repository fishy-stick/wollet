<div align="center">

<img src="./internal/webui/assets/wollet.svg" alt="Wollet" width="96" height="96">

# Wollet

**在浏览器中唤醒与安全关闭局域网内的 Windows 电脑**

[![CI](https://github.com/fishy-stick/wollet/actions/workflows/ci.yml/badge.svg)](https://github.com/fishy-stick/wollet/actions/workflows/ci.yml)
[![Release](https://github.com/fishy-stick/wollet/actions/workflows/release.yml/badge.svg)](https://github.com/fishy-stick/wollet/actions/workflows/release.yml)
[![Latest release](https://img.shields.io/github/v/release/fishy-stick/wollet?display_name=tag&style=flat-square)](https://github.com/fishy-stick/wollet/releases/latest)
[![Container](https://img.shields.io/badge/container-ghcr.io%2Ffishy--stick%2Fwollet-2496ED?style=flat-square&logo=docker&logoColor=white)](https://github.com/fishy-stick/wollet/pkgs/container/wollet)

[功能](#功能) · [快速开始](#快速开始) · [配置](#配置) · [从源码开发](#从源码开发) · [通信协议](#通信协议)

</div>

Wollet 是一套面向家庭和小型局域网的 Windows 远程开关机工具。Linux 服务端提供管理页面、设备状态和 Wake-on-LAN；Windows 客户端作为后台服务保持连接并接收关机指令。设备通过五分钟有效的一次性 Token 完成绑定，并分别持有独立凭据。

```text
浏览器管理页 ── HTTP / SSE ──> Wollet 服务端（Linux、Go、SQLite）
                                  ├── UDP Magic Packet ──> 离线电脑：唤醒
                                  └── WebSocket <────────> 在线电脑：状态与关机
```

## 功能

- 在一个响应式网页中管理多台 Windows 电脑
- 使用 Wake-on-LAN 唤醒离线设备
- 关机前显示 10 秒倒计时，可取消或立即执行
- 实时显示在线、离线、开机中和关机中状态
- 展示连接 IP、当前在线时长及 Windows 系统运行时长
- 使用仅显示一次、五分钟有效的 Token 添加设备
- 支持可选的管理员登录，以及登录与绑定请求限流
- 使用 SQLite 持久化，无需部署额外数据库
- 提供 `linux/amd64`、`linux/arm64` 容器镜像和 Windows x64 单文件客户端

> [!IMPORTANT]
> Wollet 服务端直接提供 HTTP 和 WebSocket，不负责 TLS 终止。它只适合可信局域网或 VPN；不要将服务端端口直接暴露到公网。跨网络访问时，请使用可信 VPN，或在服务端前配置 HTTPS 反向代理。

## 快速开始

### 准备工作

- 一台 64 位 Linux 主机，用于运行 Docker Engine 和 Docker Compose
- 与目标电脑网络可达，并允许向目标网段发送 Wake-on-LAN 广播
- 已在目标电脑的 BIOS/UEFI 和网卡设置中启用 Wake-on-LAN
- 安装 Windows 客户端时具有管理员权限

> [!NOTE]
> Wollet 可以发送 Magic Packet，但不能代替你开启电脑固件、网卡驱动或交换机中的 Wake-on-LAN 支持。

### 部署服务端

创建一个用于部署的目录：

```bash
mkdir -p wollet/data
cd wollet
```

将以下内容保存为 `compose.yaml`：

```yaml
services:
  wollet:
    image: "${WOLLET_IMAGE:-ghcr.io/fishy-stick/wollet:latest}"
    network_mode: host
    user: "${WOLLET_UID:-1000}:${WOLLET_GID:-1000}"
    environment:
      WOLLET_ADMIN_USERNAME: "${WOLLET_ADMIN_USERNAME:-admin}"
      WOLLET_ADMIN_PASSWORD: "${WOLLET_ADMIN_PASSWORD:-}"
      WOLLET_LISTEN_ADDR: "${WOLLET_LISTEN_ADDR:-0.0.0.0:8080}"
      WOLLET_DB_PATH: /data/wollet.db
      WOLLET_WOL_BROADCAST: "${WOLLET_WOL_BROADCAST:-255.255.255.255}"
      WOLLET_WOL_PORT: "${WOLLET_WOL_PORT:-9}"
      WOLLET_LOG_LEVEL: "${WOLLET_LOG_LEVEL:-info}"
    volumes:
      - ./data:/data
    restart: unless-stopped
    read_only: true
    security_opt:
      - no-new-privileges:true
    cap_drop:
      - ALL
    stop_grace_period: 15s
```

在同一目录创建 `.env`，至少设置管理员密码；如果部署用户的 UID 或 GID 不是 `1000`，也应在此修改：

```dotenv
WOLLET_ADMIN_PASSWORD='replace-with-a-long-random-password'
WOLLET_UID=1000
WOLLET_GID=1000
```

拉取并启动发布镜像：

```bash
docker compose pull
docker compose up -d
```

打开 `http://<Linux 服务端 IP>:8080/`，然后查看服务状态或日志：

```bash
docker compose ps
docker compose logs -f wollet
```

Compose 默认使用 `ghcr.io/fishy-stick/wollet:latest`，数据库保存在 `./data/wollet.db`。

> [!TIP]
> 长期运行时，建议把 `.env` 中的 `WOLLET_IMAGE` 固定到 `vX.Y.Z` 版本，避免下次部署时意外升级。修改配置后可先运行 `docker compose config` 检查最终值。

### 安装 Windows 客户端

从 [GitHub Releases](https://github.com/fishy-stick/wollet/releases/latest) 下载 Windows x64 客户端：

| 文件 | 适用场景 |
| --- | --- |
| `wollet-client-win-x64-runtime.exe` | 推荐；包含 .NET Runtime，下载后可直接运行 |
| `wollet-client-win-x64-framework-dependent.exe` | 文件更小；需要预先安装 x64 .NET 10 Desktop Runtime |

1. 在 Wollet 管理页面生成绑定 Token，并复制服务器地址。
2. 双击运行客户端并允许安装管理窗口提权，填入服务器地址和 Token。
3. 点击“安装并绑定”。客户端会安装为 Windows 后台服务并自动连接服务器。
4. 返回管理页面；设备显示在线后即可远程控制。

再次运行客户端可以检查服务状态、更新或修复现有安装，以及卸载服务。客户端配置位于 `%ProgramData%\Wollet`，设备密钥由 Windows DPAPI 保护。

### 更新 Windows 客户端

下载新版单文件客户端，双击运行并允许安装管理窗口提权。窗口显示已安装版本和当前程序版本：当前程序较新时提供“更新”，版本相同时提供“修复”，较旧或版本无法比较时禁止覆盖。

版本比较支持开发版与候选版，例如 `1.2.0-dev.1 < 1.2.0-rc.1 < 1.2.0`；`+` 后的构建信息不影响排序。

检测到本地绑定配置后，点击“更新”或“修复”即可保留原配对，无需填写 Token。更新不依赖服务端在线验证；后台服务启动后会尝试重新连接。凭据已失效时仍需通过“绑定／更换服务端”使用新 Token 绑定。

已配对且安装包版本更高时，窗口仅提供“更新”和“卸载客户端”，隐藏地址、Token 和重新绑定入口。完成更新后，运行同版客户端可进行修复或重新绑定。

管理窗口的“运行状态”每 5 秒自动检查，也可手动刷新；安装、更新或卸载期间暂停检查，完成后恢复。运行状态与操作结果分别显示，刷新不会覆盖正在填写的地址或 Token。

更新先暂存程序，再停止服务并替换文件。失败时会尝试恢复原程序及服务运行状态；恢复未完成时，错误提示会给出后续修复方式。更新过程中请等待操作完成后再关闭窗口。

不要通过卸载来更新：卸载会删除本地设备凭据。

Windows 客户端的绑定、状态检查和后台连接均直连服务端，不使用系统代理或代理环境变量。

### 同步关机倒计时

服务端和客户端均支持同步关机能力时，网页点击关机便在客户端开始十秒倒计时。目标电脑显示居中的环形倒计时弹窗，两端均可取消或立即执行，无需客户端再次确认。普通用户提示组件随登录启动；直接以管理员身份安装时，请在安装完成后关闭管理窗口以启动当前会话提示。

关闭网页或临时断网不会取消已接受的计划，本地按钮仍可操作。锁屏、无人登录或提示组件不可用时，后台服务继续执行；服务重启、更新和系统睡眠恢复会取消未执行计划。

从 Windows 客户端 v1.3.0 起，本地桌面和远程桌面（RDP）均支持倒计时。每个处于活动且已解锁状态的交互会话都可以取消或立即执行同一台电脑的关机计划。锁屏或断开连接时隐藏提示，解锁或重连后按后台剩余时间恢复。

网页显示“结果尚未确认”时，请等待查询或在客户端操作；这不表示关机已取消。已提交系统的关机不自动重试。旧客户端保留网页本地倒计时流程。

模拟器默认启用关机计划能力，`--shutdown-plans=false` 测试旧流程，`--local-cancel-after=3s` 模拟本地取消，`--exit-on-shutdown=false` 保留进程便于检查终态。模拟器不会关闭真实电脑。

### 连接 IP 与运行时长

管理页面显示连接 IP、当前在线时长及系统运行时长。IP 由服务端读取客户端 WebSocket 连接的实际对端地址，局域网直连时就是设备连接所用的 IP；经过 NAT 或反向代理时显示服务端看到的对端地址，不自动采用转发请求头。当前在线从客户端 WebSocket 连接成功开始，页面刷新不重置，断线重连后重新计时。系统运行使用 Windows 内核运行计时，包含睡眠和休眠；快速启动可能保留原时长，完整重启后归零。

旧客户端也可显示 IP 和当前在线，系统运行显示未知。离线时隐藏当前值；状态连接中断或运行时长样本过期时暂停对应计时并显示待同步／待更新。IP 属于当前连接，不随运行时长样本过期。页面提供“时长说明”解释口径，过期样本可查看采样时间。

模拟器默认上报模拟运行时长，IP 同样由服务端采集；`--system-uptime=24h` 指定初始模拟时长，`--device-status=false` 验证旧客户端行为。模拟时长不代表运行模拟器的电脑开机时间。

## 配置

| 环境变量 | 默认值 | 说明 |
| --- | --- | --- |
| `WOLLET_IMAGE` | `ghcr.io/fishy-stick/wollet:latest` | Compose 使用的服务端镜像 |
| `WOLLET_ADMIN_USERNAME` | `admin` | 管理员用户名 |
| `WOLLET_ADMIN_PASSWORD` | 空 | 非空时启用登录；留空时禁用管理员认证 |
| `WOLLET_LISTEN_ADDR` | `0.0.0.0:8080` | HTTP 监听地址 |
| `WOLLET_DB_PATH` | `/data/wollet.db` | SQLite 数据库路径；Compose 中固定为此值 |
| `WOLLET_WOL_BROADCAST` | `255.255.255.255` | Wake-on-LAN IPv4 广播地址；多网卡环境可使用定向广播地址 |
| `WOLLET_WOL_PORT` | `9` | Wake-on-LAN UDP 端口 |
| `WOLLET_LOG_LEVEL` | `info` | `debug`、`info`、`warn` 或 `error` |
| `WOLLET_UID` | `1000` | Compose 容器用户 UID，应能写入 `./data` |
| `WOLLET_GID` | `1000` | Compose 容器用户 GID，应能写入 `./data` |

`WOLLET_ADMIN_PASSWORD` 为空时，管理页面和管理员 API 不要求登录，服务端会在启动日志中发出警告。除隔离的测试网络外，请设置独立且不易猜测的密码。

备份数据库前，建议停止容器；如需不停机备份，请使用 SQLite 在线备份工具。

## 安全设计

- 管理员会话使用 `HttpOnly`、`SameSite=Strict` Cookie，默认有效期为 12 小时。
- 管理员写操作要求同源 `Origin` 或 `Referer`，服务端不启用 CORS。
- 登录按来源 IP 限制为每分钟 5 次，设备绑定限制为每分钟 30 次。
- 一次性 Token 的明文只返回一次，服务端仅保存其 SHA-256 哈希。
- 每台设备使用独立的 256 位密钥；服务端保存哈希，Windows 客户端使用 DPAPI 保存密钥。
- 容器默认只读运行、移除全部 Linux capabilities，并启用 `no-new-privileges`。

## 从源码开发

服务端需要 Go 1.26。管理页面使用原生 HTML、CSS 和 JavaScript，并嵌入 Go 二进制，不需要单独的前端工具链。Windows 客户端使用 C#、.NET 10 和 WPF。应用层不依赖 UI 框架，后台服务负责关机计时，桌面窗口只展示状态和提交本地操作。

### 服务端

```bash
mkdir -p data
export WOLLET_DB_PATH=./data/wollet.db
export WOLLET_ADMIN_PASSWORD=development-password

go run ./cmd/wollet serve
```

构建服务端、模拟客户端并检查就绪状态：

```bash
go build -o wollet ./cmd/wollet
go build -o wollet-sim ./cmd/wollet-sim
./wollet healthcheck --url http://127.0.0.1:8080/readyz
```

本地构建 Docker 镜像时，请显式传入本次构建的版本号，例如：

```bash
docker build --build-arg VERSION=1.2.0-dev.1 -t wollet:local .
```

示例版本号仅用于说明构建参数，请按实际构建替换。镜像标签 `local` 不会自动成为程序版本。未传入 `VERSION` 时，服务端报告 `unknown`，页面和客户端会显示“版本未知”，刷新无法补出版本号。重建后需重新创建服务端容器才会生效。直接使用 `go build` 时可通过 `-ldflags="-X github.com/fishy-stick/wollet/internal/compatibility.Version=1.2.0-dev.1"` 注入版本。

### 模拟客户端

模拟客户端可以在没有 Windows 电脑时测试绑定、在线状态和关机指令。先在管理页面生成 Token：

```bash
./wollet-sim bind \
  --server http://127.0.0.1:8080 \
  --token M7K4P-2N8QX-R6T9C-V3W5D \
  --name 工作站 \
  --mac A4:83:E7:19:2C:5A \
  --config ./data/workstation-sim.json

./wollet-sim run --config ./data/workstation-sim.json
```

模拟客户端收到关机指令后默认退出，以离线状态模拟关机，不会关闭当前操作系统。

### Windows 客户端

```powershell
dotnet restore clients/windows/Wollet.Windows.slnx
dotnet build clients/windows/Wollet.Client/Wollet.Client.csproj --no-restore
dotnet test --project clients/windows/Wollet.Client.Core.Tests/Wollet.Client.Core.Tests.csproj --no-restore
dotnet test --project clients/windows/Wollet.Client.Windows.Tests/Wollet.Client.Windows.Tests.csproj --no-restore
```

构建包含 .NET Runtime 的单文件客户端，使用 `-p:Version` 指定产品版本；下例以 `1.2.0` 为例：

```powershell
dotnet publish clients/windows/Wollet.Client/Wollet.Client.csproj -p:PublishProfile=win-x64 -p:Version=1.2.0
```

体积较小的 framework-dependent 版本使用 `win-x64-framework-dependent` Publish Profile。客户端版本号使用传入的产品版本，不自动附加提交哈希；未指定版本时显示未知。

本地测试构建可显式指定预发布版本，每轮测试递增 `dev.N`：

```powershell
dotnet publish clients/windows/Wollet.Client/Wollet.Client.csproj -p:PublishProfile=win-x64 -p:Version=1.2.0-dev.1
```

同一测试版本可通过“修复”重新安装。若已经安装 `1.2.0` 正式版，`1.2.0-dev.N` 会被视为旧版并阻止覆盖。本地构建无需打 tag。

### 发布与部署

在需要发布的提交上手动创建并推送 tag，推送才会触发 `Release` 工作流；文档和普通分支推送不会创建 tag。以下占位符需替换为尚未使用的版本号，正式版使用 `vX.Y.Z`，测试版附加 `dev.N` 或 `rc.N` 预发布标识。正式版 tag 应指向合并后的主分支提交：

```powershell
$releaseTag = "v<version>"
git tag $releaseTag
git push origin $releaseTag
```

发布前，将版本发布说明提交到 `docs/releases/<tag>-notes.md`，例如 `docs/releases/v1.2.0-notes.md`。正式版必须存在对应的非空说明，否则工作流在构建和发布前失败。GitHub Release 正文使用该文件内容，并附加客户端下载与镜像说明；不再混入自动生成的提交记录。预发布版优先读取自己的说明文件，缺少时回退到下载说明和自动生成的提交记录。

`Release` 工作流先校验 tag 的语义版本和发布说明，并执行与合并前相同的完整 CI；全部通过后才构建 Linux amd64／arm64 镜像和两种 Windows 客户端。带预发布标识的 tag（如 `v1.2.0-dev.N`、`v1.2.0-rc.N`）创建 GitHub Pre-release，不标为 Latest，也不更新 `latest` 或主／次版本镜像别名。正式 tag（如 `v1.2.0`）创建正式 Release，并更新对应镜像别名。

等待 `Publish Docker image` 成功后，在服务端部署目录的 `.env` 中指定实际发布的镜像；以下 tag 仅为示例：

```dotenv
WOLLET_IMAGE=ghcr.io/fishy-stick/wollet:v1.2.0
```

然后执行：

```sh
docker compose pull wollet
docker compose up -d wollet
docker compose logs -f wollet
```

Windows 客户端可在对应的 GitHub Release 附件中下载。已发布版本、附件和发布时间以 [GitHub Releases](https://github.com/fishy-stick/wollet/releases) 为准。发布前需核对功能目录中的正式版本映射，已发布 tag 不重复使用。

### 测试

`CI` 工作流在 Pull Request 和分支推送时运行 Go 测试（含 race detector）、`go vet`、网页测试，以及 .NET Core／Windows 两组测试，分别显示检查结果。tag 发布通过复用同一工作流执行这些检查。

```bash
go test ./...
go test -race ./...
go vet ./...
node --test internal/webui/tests/*.test.cjs
dotnet test --project clients/windows/Wollet.Client.Core.Tests/Wollet.Client.Core.Tests.csproj
dotnet test --project clients/windows/Wollet.Client.Windows.Tests/Wollet.Client.Windows.Tests.csproj
```

网页计时测试使用 Node.js 内置测试运行器，仅开发测试需要 Node.js；构建与部署服务端仍不需要前端工具链。

## 项目结构

| 路径 | 内容 |
| --- | --- |
| `cmd/wollet` | 服务端入口与健康检查命令 |
| `cmd/wollet-sim` | 跨平台模拟客户端 |
| `internal/server` | HTTP、SSE、WebSocket 与设备操作 |
| `internal/store` | SQLite 存储与迁移 |
| `internal/webui` | 嵌入式管理页面 |
| `clients/windows` | Windows 安装器、后台服务与客户端测试 |
| `docs/protocol.md` | REST、SSE 和 WebSocket 协议说明 |

推送 `v*` Git 标签会触发 Release workflow，发布多架构 GHCR 镜像、两个 Windows x64 客户端和 GitHub Release。

## 通信协议

REST API、SSE 事件、客户端认证及 WebSocket 消息格式见 [docs/protocol.md](docs/protocol.md)。v1.2.0 的功能与升级说明见 [发布说明](docs/releases/v1.2.0-notes.md)。

后续开发需求与待讨论事项见 [开发规划](docs/development-plan.md)。

Windows WPF 客户端的架构、测试结果及 Windows 10／11 验收范围见 [WPF 迁移记录](docs/design/wpf-migration.md)。
