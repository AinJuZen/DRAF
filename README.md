# 严父 DRAF

**中文** | [English](README.en.md)

> **让一个 AI 去管其他 AI。**

**严父（DRAF）** 是一个 Windows 小工具：在一个文件夹里建一个「工作区」，把活拆成一张张**工单**，交给你本机的各种 AI（Codex、Claude Code、Gemini、豆包、WorkBuddy、Trae、Qoder…）去干；谁接了、做到哪、交了什么，一张**台账**看得见。

![主界面](docs/screenshots/01-main.png)

## 它是什么 / 不是什么

- 是：一个**文件驱动**的 AI 工单台 —— 派单、领单、回执、验收、归档，全靠磁盘上的 md 文件。
- 是：**单文件 exe**（约 500 KB，.NET Framework 4.x 系统自带）、**零依赖**、**不联网**、不上传。
- 不是：大模型。它自己不生成内容；它是导演，演员是你本机的 AI。
- 不是：需要注册、服务器、数据库的 SaaS。

| 工单与台账 | 选主管 |
|---|---|
| ![工单](docs/screenshots/02-tickets.png) | ![选主管](docs/screenshots/03-supervisor.png) |

## 怎么用（30 秒版）

1. 下载右侧 **Releases** 里的 `DRAF.exe`，双击运行（Windows 10/11 + .NET Framework 4.x）。
2. 选一个空文件夹当**工作区** → 新建一个**任务**。
3. 选一个 AI 当**主管**（程序会自动发现本机的 AI；没有的可以手动指定 exe）。
4. 点「叫主管」—— 它把一句口令复制到剪贴板，并把主管的窗口顶到前面；你把口令发给它。
5. 之后只跟主管说话；工单、回执、验收，它在工作区里用文件完成。

> 「叫主管」只是复制口令 + 把窗口顶上来，**不会**替你写第一张工单。

## 一套约定，全是文件

```
工作区\
  index.md              工作区索引（程序维护，别手改）
  <任务>\
    readme.md           这个任务怎么用
    ledger.md           台账（程序自动生成）
    agents\
      <代号>\
        inbox\          派给它的单（一张单 = 一个 md 文件）
        inbox\在做\     领走、正在干的单
        outbox\         回执
    产出\<编号>\         这条活的产物
    _归档\              归档（可恢复）
```

- **工单**：放到 `agents\<代号>\inbox\` 的 md；文件名 `YF-YYYYMMDD-NNN.md`，首行 `派: <派单人>`；写清目标、材料、边界、交付物、验收方法。
- **回执**：干完，同编号写到 `agents\<代号>\outbox\`；**东西在哪** 要写绝对路径。
- **东西在哪** 是验收的关键：程序会核对路径是不是真的存在、非空；没给地址 = 没交接。状态从「地址没写」到「已完成」都是程序算出来的。
- **台账**：`ledger.md` 一张表，最近的在上面；自动生成，不靠人填。

## 状态怎么读

`待执行 → 执行中 → 已完成 → 已提交 → 已处理`；另有 `撞号`、`地址没写 / 地址不全 / 地址失效 / 地址读不到 / 产物为空` 等提示。看板里「要看一下」专门查异常。

## 它会在你电脑上做什么

- 读**注册表 / 进程 / 窗口**，自动发现本机的 AI Agent（可以「隐藏」「自定义」）。
- 「叫主管 / 转告主管」会把对应 AI 的窗口**顶到前台**（否则你发不到那条口令）。
- 只在工作区那个文件夹里写它自己的东西；**不联网、不上传**。
- 没有签名，杀软可能误报 —— 源码在这，可自行编译。

## 构建

需要 Windows 自带的 .NET Framework 4.x 编译器（`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`）：

```powershell
powershell -ExecutionPolicy Bypass -File scripts\build.ps1
# → dist\DRAF.exe
```

版本号在 `src\v46_AssemblyInfo.cs`。

## 支持严父

严父是 MIT 开源、免费使用的。如果它帮到了你，欢迎纯自愿赞赏，用来支持后续维护与更新：

- 爱发电（微信 / 支付宝）：<https://afdian.com/a/juzen>
- 微信赞赏码（小额，单笔 ≤200 元）：见 [DONATE.md](DONATE.md)

赞赏不是购买软件，不解锁任何功能，也不改变开源许可；不承诺具体功能或时间。Star、Issue、PR 同样是很好的支持。

## 目录

```
src\        15 个 v46_*.cs + AI_MAP.md（内置 AI 操作地图）+ app.manifest + 图标
scripts\    build.ps1
docs\       截图、赞赏码（docs\sponsor\）
DONATE.md   赞赏方式
CHANGELOG.md
LICENSE     MIT
```

## 许可

**MIT** © 2026 痒局长（B站 @痒局长 · GitHub @AinJuZen）

随便用、随便改、随便发（含商用），保留署名与许可声明即可。详见 [LICENSE](LICENSE)。
