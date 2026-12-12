# NOTI `0x006C` `EVENT_INFO`

## 财宝之城活动列表（#532）

**CurrentImplementation**。本服管理身份 `10532` 在活动启用且位于有效期内时贡献一条详细记录，包含 GM 配置的标题、有效期和操作说明。选角和在线变更使用现有完整列表，关闭及到期时移除。

**ClientVerified（开放列表）**。2026-12-11，1123 重连隔离服 `bc3c9e534` 后，活动日历显示「壕罐的财宝之城」和 12/10–12/24 的测试期，详情窗可读到暗黑城山麓入场与活动广场兑换说明。同一会话的启停和到期刷新仍待 A21 实机确认。[实机步骤](../../../Document/tasks/a21-activity-532/user-test.md)

## 分段热时（#509）

**ClientStatic / CurrentImplementation。** 身份 `15` 在 A21 RVA `0x0101A3F3` 开启热时模式，关闭路径移除该模式。服务端在原生显示已启用、PVF 阶段表与期次一致且活动有效时投影无详情身份 `15`。阶段数据沿用 [NOTI `0x0024`](NOTI-0x0024.md#509-原生热时阶段消费者clientstatic)。[原生提示与角色着色](../../patterns/a21-hot-time.md#原生阶段提示与角色着色)

## 宾果（#96）

**CurrentImplementation（候选）。** 托管活动 9696 启用且在有效期内时，选角及活动刷新投影详细条目；关闭时移除。标题、活动期和说明来自 GM 配置，LinkKey 留空。9696 不是 A21 原生宾果入口。原生棋盘是唯一玩法，开放时同时附加无详情、空启停提示的身份 106。A21 b1 VA 0x0139D331 查询 106 并控制 HUD 0x4C；VA 0x013991B7 检查 0x4C 后可打开 0xD8。1123 实机确认原生棋盘打开；开箱与发奖尚待实机。[活动验收](../../../Document/tasks/a21-activity-96/README.md)

## 麻将挑战（#535）

**ClientStatic / CurrentImplementation。** A21 dev 与 upstream-ref 的 `event/eventlistwindow.evt` 均将 `chn mahjong event window 0 0` 登记为活动索引 `458`。活动链接解析器在 VA `0x01410A6C` 引用该名称，已初始化时从 VA `0x01412D1C` 返回麻将窗口 `0x01E2`。原麻将桌脚本另用 `[event open] 2248 50 40`。托管活动开放时同时发出 `2248` 的无详情启用条目与 `458` 的详细窗口条目，复用原生链接 `chn mahjong event window/0/0`。同期活动说明的参与入口为暗黑城土豪金麻将桌。[活动验收](../../../Document/tasks/a21-activity-535/README.md)

**ClientStatic / A21 现场状态。** NPC 动作 `0x95` 经 `VA 0x025AA89C → 0x02593450` 遍历 NPC 脚本的 `[event open]` 三元组表。现场可读到服务端条目 `458` 及解析后的窗口 `0x01E2`，同时麻将桌的三元组表为空。隔离 PVF 在 `[role]` 前放置对应于窗口条目的 `[event open] 458 50 40`。针对此入口，应用层仍以窗口内的 `0x0456` 接收开局。[活动验收](../../../Document/tasks/a21-activity-535/README.md)

**ClientVerified。** 2026-12-08 1123 使用新版隔离 PVF 确认正常开窗，客户端缓存含 `458 50 40`，窗口 `0x01E2` 已打开，服务器设置 `promptWindow=false`。服务端随后完成开局、摸牌、弃牌与回合推进。[活动验收](../../../Document/tasks/a21-activity-535/README.md)

## 限时特卖（#540）

**ClientStatic / Confirmed。** 特卖面板的购买按钮在 RVA `0x002CDFB7` 将 `2290`（`0x08F2`）交给客户端活动身份查询（VA `0x0141A170` → `0x014172D0`）。查询为假时不发送购买请求。日历解析器 RVA `0x01011758–0x01011788` 把字符串 `hot deal event window` 登记到标识 `0x04E2`，在 `0x01012E3C` 解为弹窗类型 `0x02E4`。按照日历链接共同的两处斜杠语法，服务端发送 `hot deal event window/0/0`。

**CurrentImplementation / ClientVerified（日历入口）。** GM 托管活动 `10540` 开放时，投影携带链接的客户端详细活动 `2290`，没有部署开关。隔离 TCP 核对 `2290` 条目和链接，用户实机确认可从活动日历打开交易页并完成购买。详见 [购买请求](../client-to-server/0x049A.md#540-限时特卖)。

## 超级战舰格拉西亚（#545）

PVF / Confirmed：赛丽亚房间的 NPC 20070 声明 `[open visible event] 109`。CurrentImplementation：托管活动 109 在有效期内走现有选角及活动刷新的 EVENT_INFO 路径。装置的显示和点击均待 A21 实机验收。[玩法及证据](../../../Document/tasks/a21-activity-545/README.md)

## A21 无详情活动记录（2026-10-15）

证据等级：`ClientStatic / High`，不是 `ClientVerified`。客户端 SHA-256 仍为机器区所列 `1F8244D3…B00DD`。

每条记录公共前缀为 `u16 EventId + u32 reserved + u32 StartNotice字节数/内容 + u32 EndNotice字节数/内容 + u8 HasDetail`。`HasDetail=0` 时本条记录结束，不附带标题、链接、时间或末尾详情状态。两个通知为空时记录共 15 字节。整包保留 `u16 count` 及循环后的尾字节 0。

A21 VA `01419A31` 读取详情开关，零值跳至 `01419CBC`，之后公共路径在 `01419D5C` 插入活动身份表。因此无详情仍能满足 `014172D0` 的活动存在性查询。UI 是否完全隐藏需要实机确认。详细取证见 [69/75 调查](../../../../Document/TauKingdom-Event69-75-Investigation-20261015.md)。

`CurrentImplementation`：牛头怪乐园 2215 开启时附带无详情 ID 69；启停通知为空，避免附带提示。原有详细活动记录字节布局保持一致。相关字节回归见 `WeeklyAttendanceProtocolTests.Calendar_detail_less_entry_uses_short_record_without_displacing_visible_entries`。

## 共享依赖69的服务端聚合（2026-10-19）

`CurrentImplementation`：牛头2215、南部2330分别声明无详情69，聚合按EventId唯一化。无详情条目的日期不发送，允许各自日期不同；开始/结束通知及其他线上可见内容冲突则拒绝，不静默选一份。关闭或过期任一活动，另一活动仍开放时保留69；全部不活动时移除。

`ClientStatic / High`：`01419CBC..01419D6F` 查询已有身份，仅在缺失时插入。没有进行“双69实帧”的客户端实验；聚合去重是明确的本服发送策略，并非两条69已实机证明无副作用。

## 安图恩团队频道入口（2026-11-19）

- `ClientStatic / High`：A21 系统菜单的团队频道分支在 VA `013AB047` 传入身份 `181`，经 `014172D0` 查询。返回零时，`013AB05E` 请求文本 `0x7D2D` 并走公告弹窗。频道窗口在 `00F8E9B6` 与 `00F8FF06` 查询同一身份。
- `UpstreamStatic`：ServerS4A21 的 `EventInfoBodyBuilder` 在身份 `181` 缺失时附加一条无详情记录，通知文字为空。
- `CurrentImplementation`：JP86 在已配置登录环境 `23` 时合成无详情身份 `181`，由活动信息统一聚合，选角和活动刷新均使用此投影。角色的任务 `12829` 准入检查由频道规则执行。

## 众神之墓（#517）

- `ContentStatic / Confirmed`：赫尔墨斯 `20091` 的 PVF 声明以活动 `2285` 开放显示。
- `UpstreamStatic / High`：第三方 S4A21 v3.3 的 `EventInfoBodyBuilder.Build` 在 Kronos 活动有效且列表无 `69/75` 时附加无详情身份 `69`。该版本的 `KronosNpcBodyBuilder` 另有动态 NPC 投影。
- `CurrentImplementation`：GM 活动 `10002` 启用时投影客户端身份 `2285` 和共享身份 `69`。三国 GM 活动 `2285` 单独投影客户端身份 `4115`。赫尔墨斯点位经 [027F](NOTI-0x027F.md) 动态投影。`ClientVerified / WireCaptured`：实机确认赫尔墨斯区域移动和门口选图。[候选与实机步骤](../../../Document/tasks/a21-activity-517/README.md)

## A21 浮潜活动入口（#510）

- **ClientStatic / Confirmed**。使用 [#510 的 A21 RVA 镜像](../../../Document/tasks/a21-activity-510/README.md#隔离验证)。城镇 HUD 更新 VA `0x0139E337–0x0139E387` 查询日历身份 `2361`，同时检查游戏状态等于 1、频道判定 `0x0163D0C0` 为假，通过时显示 HUD 项 `0x465`，否则隐藏。HUD 分派 `0x0139AE8B–0x0139AE99` 给该项登记回调 `0x0138DA60`，回调切换原生窗口 `0x387`，窗口初始化发送 [CMD `0x04DF`](../client-to-server/0x04DF.md)。[一期实机记录](../../../Document/tasks/a21-activity-510/user-test.md#2026-12-08-一期验收)
- **ClientStatic / Confirmed**。extra reader 在 `0x01417768` 读计数、在 `0x014177A7–0x01417812` 读每项 `u16 eventId + 12×u32`。VA `0x0141802C–0x01418078` 对 2361 把头三个值传给窗口 `0x387`。窗口 VA `0x005013B0` 保存第一个值、将第二个减 1 后保存，并把第三个交给子控件。第三方 S4A21 v3.3 将三者投影为累计目标、期次和累计奖品 ID，字段语义待实机差分。
- **CurrentImplementation（#510 工作树）**。活动 2361 开放时写入额外条目，前三个 u32 为累计目标 10、当前期次 1–3、累积奖励 490002424，后九个补零。国服历史窗口和说明支持目标与奖励语义，三期切换及计数显示待本分支实机。
- **ClientVerified（一期寂静城显隐）**。萌萌鲨 `20184` 的地图点位由 PVF 提供。NPC 脚本按 `[open visible event] 2361` 读取活动状态。1123 在 `22:0` 同一会话内验证停用即隐藏，重新启用在原位显示一个。[#510 显隐记录](../../../Document/tasks/a21-activity-510/implementation.md#萌萌鲨显隐)

<!-- rks:machine:begin -->

> **本区由静态分析自动生成，重新运行会整体覆盖；请勿手工编辑。**
> 需要修正字段含义时改 `patterns/data/meanings/*.tsv`，需要修正布局请改提取器。
> 本区之外的一切内容属于人工区，重新生成不会触碰。

## 身份

| 项 | 值 | 来源 |
|---|---|---|
| Endpoint | Game | 帧协议基线 |
| Direction | Server → Client | 接收注册表普查 |
| Command 族 | `0x00`（NOTI） | 客户端两张注册表的分表证据 |
| Type | `0x006C` | 同上 |
| 名称 | `EVENT_INFO` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 56 + n×2   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x2780]` |
| 2 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x2780]` |
| 4 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x55]` |
| 5 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x56]` |
| 6 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x48]` |
| 8 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x44]` |
| 12 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x4c]` |
| 16 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x54]` |
| 20 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x5c]` |
| 24 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x60]` |
| 28 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x68]` |
| 32 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x64]` |
| 36 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x70]` |
| 40 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x7c]` |
| 44 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x78]` |
| 48 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x80]` |
| 52 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x74]` |
| **重复组 g1 ×n** |  |  | *以下字段按运行时计数重复；其后字段的偏移随重复次数变化* |  |  |
| &nbsp;&nbsp;↳&nbsp;0 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x50]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x01019E30` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- rks:a12:begin -->

> **本区结论得出于 A12 客户端**（SHA-256 `F78F0AEA…`），**A21 上尚未复核**。
> 按迁移规则，本协议在 A21 上重做完成后整区删除；在那之前它是脚手架，不是 A21 的记录。
> 迁移状态见[协议清单](../../catalog.md#a12-内容的退场)。

## 实测字段表（运行时读取跟踪）

客户端**实际**读取这条协议的方式，由运行时读取跟踪测得（做法见 [game-receive](../../patterns/game-receive.md#四个原语是唯一出口)）。

**本节优先于机器区的 Body 表。** 机器区那张表由静态走图产出，在 S→C 上普遍止步于打包区，给出的是下界；载荷多形时它只描述其中一形，却读起来像描述了整条协议。本节是实测，但**只给边界，不给含义**——`含义` 一列留给人填，偏移已确证之后用实机改值做差分是最便宜的填法。

### 形状 body 3 字节

| Offset | Size | Enc | 读取者 RVA | 实测值 | 含义 |
|---:|---:|---|---|---|---|
| 0 | 2 | `u16` | `0x00B7F219` | 0 | — |
| 2 | 1 | `u8` | `0x00B7E394` | 0 | — |

读取 2 次，消费到偏移 **3**。


## 证据与样本

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

观察记录见上方「实测字段表」，其证据是归档的运行时读取跟踪
[read-trace-20260817-entry-batch](../../patterns/data/traces/read-trace-20260817-entry-batch.log)。
尚无单帧 hex 样本；取得后按 `<type>-<日期>-<序号>.hex` 存入同级 `samples/`。

## 服务端实现映射

尚未实现。**注意**：本协议已在实机流量里出现（见上方实测字段表），"尚未实现"指的是
服务端侧没有对应 slice，不是"没观察到"。

## 待实机补全

- [ ] 字段真实含义（把上表中的 `unknown` 逐个换成有证据的结论）
- [ ] 用真实样本校验 `BodyLength` 规则是否闭合

## 逆向工作日志

<!-- 走过的死胡同也要写：它能避免下一个人重复同样的尝试。 -->

<!-- rks:a12:end -->

## A21 活动日历闭环（2026-10-05）

证据等级：**ClientStatic / High**；尚未 ClientVerified。当前客户端与 PVF 身份、VA01419E30 注册、VA014196B0 detail reader 和 VA01417650 tail reader 原始证据见 [A21 数据契约](../../../Document/tasks/event-weekly-attendance/evidence/client-data-contract.md)。旧机器区的静态下界不是丰富 entry 的完整长度，A12 空列表跟踪仅证明空形状。

A21 主表：u16 entryCount；每项 u16 eventId、u32 未知值、开始/结束通知各 dstring、u8 hasDetail；有 detail 时 u8 flagA、u8 flagB、标题/短名/第三字符串各 dstring、u32 startUnix、u32 endUnix、linkKey/description 各 dstring、u8 enabled。当前2208首例随后写空 extra 表的 u8 count=0；空形状仍是3B。原始 tail reader 在 manager 存在 event9 时还有前置 `u8 count + count×u16` 条件分支，然后才读 extra 表（每项 u16 eventId+12×u32）。event9 的赋值时序未完全闭合，当前 encoder 没有覆盖该活动组合，不能视为全部活动的通用布局。

所有 dstring 为 u32 编码字节长度+窄字符串。当前006C统一使用严格 **UTF-8**，长度为实际编码字节数；GM配置接受合法Unicode文案，拒绝孤立代理项，不静默替换。

2026-10-05编码结论修正（Confirmed）：先前按 [calendar-text-encoding.txt](../../../Document/tasks/event-weekly-attendance/evidence/calendar-text-encoding.txt) 的原始客户端静态默认值936选择GBK，遗漏实际客户端补丁。`DNF-JP-86-ClientHack/ClientHack/plugins/0020_client_compatibility/client_compatibility.c` 的A21分支在RVA `00026BE1`把初始化立即数936改为65001。对正在运行的 `E:/Project/DNF/ClientStore/versions/content/0.3.2/DNF.exe`（PID30016）只读核查：VA `00426BE0`为 `68 E9 FD 00 00`（push65001），全局VA `03B89610`实际为65001；用户截图同时显示活动日历和原生签到窗口已打开、动态标题乱码。原始静态证据保留，但不再代表打补丁后的运行环境。UTF-8修正后的客户端显示仍待复测，不扩大为完整签到玩法ClientVerified。

当前实现由注册活动实例投影日历，2208 detail 的 flagA=0/flagB=5 来自上游 seed，含义尚未闭合；第三字符串和 tail 为空。linkKey `total attendance check event/0/0` 满足原生解析语法，静态映射到窗口0x1E1，但可点击效果仍须实机确认。配置有效期、启停和内容有效性同时控制日历与玩法。

CurrentImplementation：活动声明的条目由 [EventManagementDomainService](../../../Server/src/Dfo.Server.Application/Events/EventManagementDomainService.cs) 汇集，[EventInformationMessage](../../../Server/src/Dfo.Server.Protocol/Game/ManagedEvents/ManagedEventMessages.cs) 编码。选角入场组帧与 [EventsChangedHandler](../../../Server/src/Dfo.Server.Protocol/Game/ManagedEvents/EventsChangedHandler.cs) 共用 EVENT_INFO 段，有效通关、签到、配置及到点启停经活动刷新更新。自动编码/隔离HTTP与消息派发证明服务端闭环，不能替代真实窗口验收。

**CurrentImplementation（#531 候选）**。全职业成长支援出厂关闭。开放时沿既有活动日历发布服务端编号
`2531`、有效期和档位说明。玩家通过普通升级达档，在原有邮箱领取奖励。该活动编号及入口是本服首版设计。
[规则与验收](../../../Document/tasks/a21-activity-531/README.md#可玩首版)


## 随时出席活动扩展行

**ClientStatic / Confirmed**。活动扩展表的 RVA `0x010177A3–0x010177B0` 读活动 ID `u16`
和该行首个 `u32`。RVA `0x010180C8–0x010180FE` 识别 2370，将首参数传给窗口 `0x01FD` 的更新方法。

**CurrentImplementation / WireTest**。启用 2370 后增加一条扩展行，首参数为推荐图目标 2，其余 11 个
参数写 0，遵循 ServerS4A21 的 2370 扩展行结构。日历条目保留空 linkKey，原生窗口可见性待实机。
[活动规则及取证步骤](../../../Document/tasks/a21-activity-544/user-test.md)

## 2026-10-14 SAO入口活动补证

**ClientStatic / Confirmed**：A21选图添加函数VA02736B90，在DGN info+44C标记为1时要求
活动0xD6（214）存在，否则VA02736CEB跳到02737646退出。绑定B1 SHA256
`CA7ECA4E7A3701B7FC8E259115AEB28502778A33DF73EED3D501DDEEAE388D14`。
**RuntimeObserved**：已加载补丁PVF的protocol2现场缓存含3600且info+44C=1，但活动树仅2208/2365，
最终选图无3600；用户截图也确认没有入口。

**CurrentImplementation**：新增入口活动注册到既有活动管理集合，按持久化开关/有效期进入登录与选角色的006C列表；
事件ID为214，LinkKey为`sao aincrad event/0/0`，默认关闭，本地测试环境显式启用。
没有修改006C codec或自动生成区，没有新的SAO实帧；追加修复后的实际显示仍待用户确认。
见 [SAO入口调查、静态指令和只读现场](../../../Document/SaoTowerEntrance-20261014.md)。

## 幸运气球 2356 附加参数

**ClientStatic / Confirmed。** VA `0141775F–01417818` 读附加行数量 `u8`，每行
`u16 eventId + 12 × u32`。2356 分支 VA `01417F88–01417FEC` 把前七个值送给窗口
`0x1F8` 的 VA `004FECF0`。前四项用于彩镖控件的物品模板，第五项写入重置上限，第六项写入
每次重置的通关门槛，第七项参与背景图索引计算。VA `025ABC77` 按活动 2356 的开放状态决定是否调起窗口。

**CurrentImplementation。** 2356 增加一行附加参数，写四个现行 PVF 彩镖编号、上限 3、配置的门槛、
背景组 1 和五个保留零。日历链接 `lucky balloon/0/0` 是依据 PVF 角色标记采用的候选拼法。
同一开关还同步无日历详情的活动标记 `10002`，该编号来自糖霜蛋糕 NPC `20176` 的 PVF 显示条件。按钮路由、NPC 菜单与颜色提示留给 A21 实机核对。


**2026-10-14 用户追加确认 / ClientVerified（有限范围）**：重新登录后“艾恩葛朗特”入口出现，
点击提示需要物品10004322“克雷娅的庇护”。支持活动214与PVF入口组合恢复选图显示；
不等于SAO入场或专用通知生命周期已验证。门票原带2014年固定期限，本轮已单独修复PVF并提供测试门票，见上述调查记录。

## 三国诸葛亮显隐（#506）

**ClientStatic / High。** A21 镜像 `AAAE2421…C8A3D` 的 NPC 路径 VA `0175A646–0175A680` 通过 `014172D0` 查询活动身份是否存在，缺项转到 `0175A801` 关闭可见性。后续交互在 `0175F2AE–0175F2D8` 也读取该条件。 `006C` 中没有详情的条目从 `01419A3F` 跳到 `01419CBC`，在 `01419D5C` 仍可写入本次活动表。

**ContentStatic / CurrentImplementation。** dev 的两个诸葛亮 NPC 原来使用活动 `2285`，同一键也由克罗诺斯入口 `20091` 使用。三国候选的 PVF 补丁给赛丽亚房入口 `20118` 使用独立键 `4115`，营地 `20119` 保留返回菜单。服务端在 GM 活动 `2285` 开放时发送无详情的 `4115` 行，关闭时完整列表省略该行。补丁补齐赛丽亚房的区域变体，实体来自静态点位。在线原地切换仍待 A21 实机验证。[PVF 补丁和验收](../../../Document/tasks/a21-activity-506/README.md#赛丽亚房间诸葛亮显隐)

## 凤凰武器 NPC 显隐（#542）

**ContentStatic / CurrentImplementation**。派生 PVF 将凤凰 NPC `20087` 放入四份赛丽亚房间脚本，并添加 `[open visible event] 30542`。开放期内的完整事件列表包含活动 `30542`，停用后从该列表移除。隔离宿主覆盖在线启用、停用和再次启用所产生的日历投影。A21 房间重载后的实际显隐及原地刷新表现待验。[隔离实机步骤](../../../Document/tasks/a21-activity-542/README.md#2026-12-05-隔离实机环境)

## 四天一挑战入口与周期

**ClientStatic / Confirmed（#543）**。A21 镜像 `AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D` 中，VA `0x0139B696` 在城镇信息栏更新时查日历活动 220 (`0xDC`)。条目通过存在性检查时，`0x0139B6AB` 创建信息按钮 `0x5B` 并从同条目取显示信息。原生窗口 `0x1F3` 在 `0x023C3EFC` 调起 `0x009CCA00` 构造国服 XUI。日历键 `choice and focus event` 在 `0x01410350–0x01410380` 关联内部键 `0x290`，已初始化分支 `0x0141034A → 0x01412C9A` 返回窗口 `0x1F3`。沿用本协议已证解析语法可得 `choice and focus event/0/0`，点击效果待实机。状态对象的内部编号 `0x33` 用于查找 [NOTI `0x029E`](NOTI-0x029E.md) 消费者。

**ClientStatic / Confirmed**。VA `0x009CDEAE–0x009CDF1F` 取活动 220 起点，用 [NOTI `0x029E`](NOTI-0x029E.md) 偏移 10 的时间值定位用于展示的左闭右开区间。每段 `0x54600` 秒，即四天，循环受 EVT 解析结果限制。该分支证明窗口如何展示周期。服务器以何种时区、时间基准和资格规则推进状态，以及期末是否允许补领，仍待采样。

主线 `6352d39b2` 的共享日历可用于后续接线。尚无该活动条目在日服开放的原始日历样本。见 [#543 调查和取证步骤](../../../Document/tasks/a21-activity-543/README.md)。

## 勇士与魔豆 extra 行（#534）

**ClientStatic / Confirmed**。RVA `0x010177B0` 把 extra 行第 1 个 `u32` 读入 `[ebp-0x44]`，`0x010177C2` 把第 3 个读入 `[ebp-0x54]`。活动 2334 分支先压第 1 字、再压第 3 字。被调函数 `0x000D99A0` 取第 3 字写入对象 `0x42+4`，供入场查地下城，取第 1 字写入 `0x42+8`，供 [0x04C5](../client-to-server/0x04C5.md) 查药剂。

**CurrentImplementation**。活动开放时在既有日历条目后追加 `u16 eventId + 12×u32` 的 extra 行，首字 `490001021`、第 3 字 `4122`，其他参数为零。活动关闭时省略其条目及 extra 行。2026-12-05 实机在前序反向参数版本报告材料不足，入站跟踪未见培育帧。修正后只读核对了客户端活动对象的两个字段，且 [栽培菜单实际发包并扣药](../client-to-server/0x04C5.md#a21-魔豆藤培育534)。原服日历待采。

## 勇士酷跑原生入场（#504）

**ClientStatic / Confirmed**。川师兄「入场」的回调 `0x002352E0` 先以 `0x10E`（270）调用 `0x0101A170 → 0x010172D0`。活动表缺项时显示 DSTR `0x8A49` 并返回。表里有 270 时才继续检查 [DGN6001 的剩余次数](NOTI-0x049A.md#504-勇士酷跑余次候选)。**ClientVerified（关闭提示）**。测试服只同步余次时，1123 点击仍显示「活动未开放」。**CurrentImplementation**。GM 活动 2504 开放时在 `0x006C` 下发无详情记录 270，关闭时从列表移除。

## 疲劳累计领奖 HUD（#523）

**ClientStatic / Confirmed**（A21 镜像 `AAAE2421…C8A3D`，以下为 RVA）。`0x00F94B4F–0x00F94B60` 注册活动身份 `0x009C`（156）到 HUD 按钮 `0x42` 的映射。`0x00F9CAAE–0x00F9CAC1` 查活动表，缺项转 `0x00F9CB67` 隐藏按钮。存在时读取疲劳活动对象；当客户端领用判断 `0x00AB9EC0` 返回假时，`0x00F9CB08` 激活按钮。达标且状态字节为零时，该判断返回真，常规刷新改走隐藏分支；另有针对达标且状态字节非零的图标处理及开窗路径，见 [0x0239](NOTI-0x0239.md#a21-累计进度与领取状态)。不能据此承诺达标时自动弹窗。

`0x00F9A501–0x00F9A50F` 把按钮 `0x42` 绑定到点击回调 `0x00F98C10`。回调在按钮处于可见状态时调起原生窗口 `0xE4`。按钮创建在 `0x00F95214–0x00F9521F` 查 `UI/Event/InformationButtonInfo.evn` 的运行时定义，缺项时退出。通用图集为 `Interface2/HUD/Information_button/Information_button.img`。

**ClientVerified（缺项现场）**。1123 进城时底部图标缺失。只读检查同一客户端进程确认活动表有 `156`，疲劳对象为 `79`、状态字节为 `0`、阈值为 `80`。HUD 活动映射有 `156 → 66`，按钮定义与实例均无 `66`。原 dev 和 upstream PVF 的按钮表都缺这一项。派生 PVF 增补定义 `66`，复用通用活动按钮 `44` 的图片起始索引 `40`，并指定「疲劳累计领奖」提示。历史原图帧索引未确认。

**CurrentImplementation**。保留 GM 配置和日历说明身份 `30523`。规则固定为 A21 PVF 的门槛、奖励和数量，活动开放时在 `0x006C` 中额外发送无详情、无公告的 `156` 行；停用或期满后不发该行。选角和在线配置刷新复用现有完整列表投影。原服条目形态未采到，当前接线尚待 A21 实机确认。

**ClientVerified（达标显隐）**。1123 在派生 PVF 下从 HUD 打开原生窗，看到 79 点及禁用的领取按钮。再耗 2 点回城后，服务端和客户端均为 81 点，HUD 对象 `66` 的可见标记被清零。日历开窗显示「您已参与过今天的活动」，数据库仍为未领取。旧服务器投影误在达标待领取时发了状态 `0`，触发 `0x00F9CAFD–0x00F9CB06` 的隐藏分支。修正后的三态投影见 [0x0239](NOTI-0x0239.md#a21-累计进度与领取状态)。

**ClientStatic / CurrentImplementation（日历入口）**。RVA `0x0100FEC3–0x0100FEEE` 注册 `fatigue use reward window` 到内部键 `0x222`，后续查找由 `0x01012C28` 经跳表回到 `0x0100FEB2`，完成初始化后转向 `0x01012C68` 返回窗口 `0xE4`。活动条目 `30523` 发送 `fatigue use reward window/0/0`，用于达标后从日历重新打开窗口。领取状态和 HUD 原生条件不变，日历点击效果待实机。
## #508 牧场公共活动信息

**CurrentImplementation（候选）**：托管活动 9508 开放时由 `FarmEvent` 声明的日历行投递已有公共详细活动项，停用或到期时不再投递。隔离宿主验证首次选角、在线停用、重开。9508 为本服管理编号，原生牧场日历身份及其对入场的影响仍为 Unknown，不能据此认为原生入场条件已通过。见[牧场候选](../../../Document/tasks/a21-activity-508/README.md#入场活动信息投影)。
### 骰子棋盘（#97）

**ClientStatic / Confirmed**。RVA `0x01019EE2–0x01019F2B` 查活动身份 `0x91`（145），命中时初始化签到骰子模块。RVA `0x00F9C995–0x00F9C9B7` 同样检查 145，维护游戏活动栏图标 `0x3D`。该模块按需登记 [CMD 0x0276](../client-to-server/0x0276.md#97-原生棋盘候选) 等接收处理器。

**CurrentImplementation**。启用后投影无详情身份 145 供客户端初始化。管理编号 9797 提供活动日历说明。停用后移除两条投影。

## 史诗之路静态入口（#538）

**ContentStatic / Confirmed**。现行 dev PVF 的赛丽亚房间地图已有湍流 1125。其 NPC 定义声明 `[open visible event] 286`，菜单余次读取 DGN6004。

**CurrentImplementation**。托管活动开放时在 `0x006C` 投影原生事件 286 的无详情行，停用时从活动列表移除该行。余次走共用 [0x049A](NOTI-0x049A.md#538-史诗之路) 编码，关闭刷新发送 0。静态 NPC 点位仍由 PVF 提供。自动验证覆盖在线启停的服务端投影，当前 A21 客户端何时重算实体显隐待实机确认。[实机路径](../../../Document/tasks/a21-activity-538/README.md#实机步骤)

## 新年礼盒显隐（2026-12-12）

**ClientStatic / ContentStatic**。商城 +0x24 为 100 的商品通过 VA 00B1B74F–00B1B762 查询活动表中的 132。缺少该 ID 时商品不入列，命中后还要满足其他条件。**ClientVerified**。1123 选角时追加无详情 132，三款礼盒均可见；移除并回选后同页均消失。未验证在线刷新。 [两份镜像与 PVF 复核](../../patterns/data/probes/a21-cerashop-columns-20261113.md)。
