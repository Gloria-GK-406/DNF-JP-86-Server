# NOTI `0x001D` `START_MAP`

## 巨龙原生计时调用

**ClientStatic / Confirmed**：本次 A21 映射镜像 SHA-256
`AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D` 中，
接收 handler RVA `00D57B30` 在 `00D57BF4` 调用 RVA `006D3F50`，后者操作巨龙 manager
内的 `+0x368` 计时对象。manager 的 `006D3EA0` 明确识别 DGN3200–3202；
`006D3ED0` 接收三个参数，`006D3FB0` 使用它们及计时值，`006D4050` 置 `+0x391`；
ACT 路径 `02276516` 调用读取该标志的 `006D3F60`。反汇编中的分支操作数为 VA，行首为 RVA。
原始窗口与可复现脚本见 [静态摘录](../../../Document/tasks/giant-dragon/evidence/a21-string-xrefs.asm.txt)、
[输入身份](../../../Document/tasks/giant-dragon/evidence/inputs.json)。

这证明既有地图通知接入原生计时对象，不增加本消息字段，也不证明参数 `7/45000/100000`
等于45秒总时限。当前服务端沿用既有 START_MAP 投影，未新增本通知的巨龙S→C原始帧归档，
因而不提升本通知逐字段的WireCaptured。普通3200入场、怪物、走门和原生提示条显示已有
限定ClientVerified；该反馈不证明最终奖励曲线、恢复入口或Boss机关全部通过。
巨龙两局C→S完成报告已另行归档，见[完成报告](../../patterns/data/traces/a21-giant-dragon-completion-20261027.md)，不能将缺少本通知样本写成所有巨龙实帧均缺失。
流程和业务边界分别见[入场流程](../../patterns/flow-dungeon-entry.md#巨龙候选流程)、
[计时奖励规则](../../../Document/tasks/giant-dragon/TimeAttackReward.md)与[收尾验收边界](../../../Document/tasks/giant-dragon/Verification.md#收尾授权与验收边界)。

## 暗精灵遗迹随机对象

CurrentImplementation / 上游参考：遗迹从 DGN 冻结房间对象，本房尾部投影一组 `u8 count + count*(i32 x,y,index,team,mode)`，
被动对象 mode1、中立200；重访只投影 `[regenerate]` 声明的对象。雾及艾丽西亚传送门的脚本和验证边界见[遗迹流程](../../patterns/flow-darkelf-ruins.md)。
非空对象尾尚待本次 A21 实机，既有普通空尾验收不扩大到此路径。

## Cell 登记物件

**CurrentImplementation。** #531 的隔离候选沿用相同对象段。登记来源的可破坏物件投影自当前 Cell，
重访会发尚未消费的对象，消费后不再投影。真 PVF 的 TCP 测试已核对首次进房、重访及
`CMD 0x0027` 重复销毁。用户已在 A21 实机确认首房绘制和击破 `54526`。新版按 8520 的接取和救援进度决定是否生成，任务入口的客户端表现待实机。
见[放置服务验收](../../../Document/tasks/a21-activity-531/dungeon-placement.md)。

## 2026-10-07 主动深渊当前投影

**CurrentImplementation / UpstreamImplementation**：offset7写冻结A/B值（1/2），普通保留2；深渊run fog=1。仅首次进入冻结深渊房附加hidden actor模板，order来自已选PVF组，模板flag1/FF；普通演员维持原向量。重访不再次发演员/掉落，也不重抽。首次深渊房的START_MAP之后发送[NOTI02A7](NOTI-0x02A7.md) APC资料。模式/隐藏位的主动深渊效果还待实机；不代表柱交互、怪物波次或奖励已经实现。见[实现边界](../../../Document/tasks/manual-hell-entry/implementation.md)。

## 2026-10-07 深渊模式字节的证据边界

RVA`00D57B30`先读取三u8、u32，再在正文offset7/8分别读取u8并写不同全局`VA03A5C8F9/03A5C8FA`，之后u32与u8。读取布局为**ClientStatic / Confirmed**；offset7的默认2、2是否表示普通模式或深渊强度等枚举含义尚未闭合，不能由当前上游/JP编码值直接断言客户端语义。

本轮没有重新闭合全部演员、物品记录和条件尾，也没有深渊实际帧与UI验收。绑定b1 SHA256`CA7ECA4E7A3701B7FC8E259115AEB28502778A33DF73EED3D501DDEEAE388D14`；[原始前缀证据](../../../Document/abyss-research-20261007/client.md#地图通知真实前缀)。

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
| Type | `0x001D` | 同上 |
| 名称 | `START_MAP` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 14   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | 当前房间在迷宫格子中的 X 坐标（maze.X） | Confirmed | 上游 DungeonNotificationBuilder.cs:110 BuildStartMap 首字节 WriteByte((byte)maze.X)；重访构造 :194 同位置同值，取自 `[ebp - 0x458]` |
| 1 | 1 | `u8` | 当前房间在迷宫格子中的 Y 坐标（maze.Y） | Confirmed | 上游 DungeonNotificationBuilder.cs:111 WriteByte((byte)maze.Y)；重访构造 :195 同位置同值，取自 `[ebp - 0x411]` |
| 2 | 1 | `u8` | 分层房间标记 layeredRoomFlag | Confirmed | 上游 DungeonNotificationBuilder.cs:112 WriteByte(layeredRoomFlag)；重访构造 :196 该位置恒写 0 并注明"分层房间标记"，取自 `[ebp - 0x468]` |
| 3 | 4 | `u32` | 本房间的随机种子 randomSeed（i32） | Confirmed | 上游 DungeonNotificationBuilder.cs:113 WriteInt32(randomSeed)；重访构造 :197 同位置写 run.Seed，取自 `[ebp - 0x458]` |
| 7 | 1 | `u8` | 深渊派对（Hell Party）模式 hellPartyMode | Confirmed | 上游 DungeonNotificationBuilder.cs:114 WriteByte(hellPartyMode)；重访构造 :198 该位置恒写 0 并注明"深渊模式"；取值来源见 Network/Handlers/Dungeon/DungeonEntryHandler.cs:1243 run.HellPartyMode |
| 8 | 1 | `u8` | unknown | — | 接收指令 |
| 9 | 4 | `u32` | 房间状态值 roomStateValue（u32） | Confirmed | 上游 DungeonNotificationBuilder.cs:116 WriteInt32(unchecked((int)roomStateValue))，形参默认值见 :101 roomStateValue = 1；重访构造 :200 该位置恒写 1 并注明"房间状态值"，取自 `[ebp - 0x4b0]` |
| 13 | 1 | `u8` | 房间状态标记 roomStateFlag：首次进入写 1，重访写 0 | Confirmed | 上游 DungeonNotificationBuilder.cs:117 WriteByte(roomStateFlag)，形参默认值见 :102 roomStateFlag = 1；重访构造 :201 该位置恒写 0 并注明"重访为 0"，取自 `[ebp - 0x41a]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D57B30` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- rks:a12:begin -->

> **本区结论得出于 A12 客户端**（SHA-256 `F78F0AEA…`），**A21 上尚未复核**。
> 按迁移规则，本协议在 A21 上重做完成后整区删除；在那之前它是脚手架，不是 A21 的记录。
> 迁移状态见[协议清单](../../catalog.md#a12-内容的退场)。

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## 根特北门 AT-5T 初生（#459）

**ClientStatic / Confirmed。** A21 RVA `0x00D58665–0x00D586C2` 在对象生成组内逐项取五个 `u32`，送同一房间队列。记录顺序为 X、Y、模板、阵营、生成模式。模式 `0` 走含载具的怪物工厂。队列与独立 [NOTI 0x0128](NOTI-0x0128.md) 的关系和镜像哈希见该页。

**ContentStatic / S4A21Reference。** dev 与 release PVF 的 DGN88 `dungeon/Act7/gentnorthgate_r.dgn`，普通迷宫 MAP `22435` 位于逻辑格 `(3,1)`，声明 AT-5T `61235`、世界坐标 `(216,240)`、中立阵营。任务 `2159` 的车在 MAP `57350`、逻辑格 `(0,1)`、世界坐标 `(687,324)`。任务 `2160` 的车在 MAP `57358`、逻辑格 `(1,0)`、世界坐标 `(330,287)`。任务 `2161` 的迷宫没有该声明。`61235` 同时存在于怪物和被动对象的编号表。载具模板 `monster/NewMonsters/Riding/at_5t/at_5t.mob` 声明 `[ridable object]`，参照服把它写为阵营 `200`、模式 `0`。

**CurrentImplementation。** [DGN 内容源](../../../Server/src/Dfo.Server.Infrastructure/Content/PvfDungeonDefinitionSource.cs) 只读取 DGN88 内已核实的单对象中立载具组，[迷宫布局](../../../Server/src/Dfo.Server.Application/World/DungeonStructureRuleService.cs) 冻结所选迷宫的对象。现有编码器在该车所在格首次进房发生成组。重访不重发车，PVF 的 `[regenerate] 99` 实际行为待核。候选帧回归见 [NorthGateStartMapTests](../../../Server/tests/Dfo.Server.Protocol.Tests/Game/DungeonEntry/NorthGateStartMapTests.cs)。

**ClientVerified。** 2026-11-30，A21 单人普通 DGN88 可见车辆且可驾驶。任务 `2159` 的剧情路线从 `57350` 挂载后完成通关。两条路线均有原生 [0x013C 上报](../client-to-server/0x013C.md#2026-11-30-单人实机上报)，初生对象组正文以自动验证为证。重访和多人可见性待补。[实机记录](../../../Document/tasks/a21-dungeon-mechanisms-459/verification.md#2026-11-30-实机结果)

## 2026-10-09 APC 类型保留

**PVF / CurrentImplementation**：根特南门循环房间 57323 的 `[ai character]` 包含
`14003 ... [monster] [boss]` 和 `10610 ... [monster] [normal]`。
服务端现在按 APC 类型带 `5 + rank(0..3)` 投影，因此 Boss APC 为 8、普通 APC 为 5，
不再统一投影为 5。对应映射有上游 A21 `DungeonActorTemplateProjector` 和本仓幻影塔内容源
交叉证据；本次实机验收待部署后测试。记录长度、身份序列和 APC 内部索引布局保持原样。

本帧尚无 recv 侧抓包，但**已由服务端实际发出并被客户端接受**（实机 2026-08-18）：
角色因此站进了教程副本的第一个房间。以下是机器区之外的内容，机器区的字段计数
（14）是静态分析在间接调用处停下的位置，不是体长。

## 机器区之外：偏移 14 起还有这些

上游 `Network/Builders/Dungeon/DungeonNotificationBuilder.cs` 的 `BuildStartMap` 在偏移 14
之后继续写：

| Offset | Size | Enc | 含义 | 来源 |
|---:|---:|---|---|---|
| 14 | 2 | `u16` | **本房间的地图 id** | builder `WriteUInt16((ushort)maze.Index)` |
| 16 | 1 | `u8` | 怪物条数 n | `WriteByte((byte)maze.Monsters.Count)` |
| 17 | 18×n | | 每怪：`u16 模板序` `i32 包内序号` `u16 全局序号` `i32 code` `u8 等级` `u8 类型` `u8 flag0` `u8 flag1` `i32 额外状态` | 同上循环体 |
| — | 1 | `u8` | 预生成建筑掉落条数 m | |
| — | 19×m | | 每项 19 字节：对象序号 / 全局序 / 模板 id / 值 / 耐久 / 增幅型 / 增幅值 / 2 字节扩展 / 1 字节扩展 | |
| — | 1 | `u8` | 深渊迷雾标记 | |
| — | 1 | `u8` | 可骑乘对象**分组数**；为 0 时后面直接跟下一字段 | |
| — | ... | | 每组：`u8 本组数量` + 每个 `i32 x` `i32 y` `i32 对象序号` `i32 阵营` `i32 0` | |
| — | 1 | `u8` | 队伍位次，单人为 `0xFF` | |

空房间（无怪、无掉落、无可骑乘）的体长因此是 **21 字节**。

## 偏移 14 是地图 id，不是迷宫序号——用错会崩

上游那个字段在类型里叫 `MazeSumInfo.Index`，名字读起来像"迷宫序号"，**它不是**。两条旁证：

- 血色祭坛分支往同一个位置传的是 `(ushort)sentMapId`（`DungeonMapHandler.cs:568`）
- 深渊那段日志把它和另一个 map id 并列打印：`hellMap={maze.Index} normalMap={hellRoomInfo.NormalMapId}`

迷宫序号另有其位——它是 [`0x001C`](NOTI-0x001C.md) 里的 `modeFlag`，而且是 `u8`。

**实机判别（2026-08-18）**：这里误写迷宫序号 `0` 时，客户端进度条正常走满，
随后**切换时黑屏、等待数秒、进程崩溃**——即"加载一个不存在的地图"的表现。
改成房间地图 id（教程起点房间 `61000`）后角色正常站入。

*教训*：上游的字段名是转录来的线索，不是定义。一个叫 `Index` 的字段可以是 id。

## 服务端实现映射

`Server/src/Dfo.Server.Protocol/Game/DungeonEntry/DungeonEntrySlice.cs`。
当前**怪物条数固定发 0**：本帧全部字段都来自上游转录，先用最小载荷换"客户端认不认这个形状"，
已获肯定答复；怪物待迷宫怪物表建模后填入。

## 待实机补全

- [ ] 房间内有怪时客户端的表现，以及 18 字节怪物记录各字段的实机含义
- [ ] 换房（重访）时 `roomStateFlag` 写 0 的实际差异

<!-- rks:a12:end -->

## A21

**2026-08-26。** 上面的机器区由 **A12** 客户端（SHA-256 `F78F0AEA…`）的静态普查生成。
本节记录 **A21** 客户端（SHA-256 `1F8244D3…`）上不同的部分。判据是 A21 参照会话的字节
（[原始字节](../../patterns/data/traces/a21-reference-entry-bytes-20260825.md)）与本仓的线级重放
（[副本段对照](../../patterns/data/traces/a21-dungeon-wire-20260826.md)），以及产出那份参照的
服务端自己的构包器。

**23 字节，不是 21。**

两处不同：

1. **房间地图号是 `i32`，不是 `u16`。** 值没变，宽度错了——这是两个字节里的两个。
2. **偏移 7 那个字节默认是 2，不是 0。** 本仓把它当深渊模式标志写 0；A21 的构包器把它
   默认成 2（普通副本标记），参照会话的两帧 `START_MAP` 也都是 2。

顺带纠正一个曾经的猜测：`[0]` 就是当前格的 X。参照第二帧 `01 01 00 …` 是 X=1、Y=1，
不是「是否换图」。

### 2026-08-26：怪物表在这一帧里，空表等于房间里没东西可打

**23 字节是「房间里没有 actor」的长度，不是这一帧的长度。** 之前把它当成定长，是因为参照
会话（魔枪士，副本 10005）的前两间房**本来就没有怪** —— `Tutorial_Demonic/tutorial(0,1)_start.map`
整张图没有 `[monster]` 段。空表和它逐字节相同，所以这个缺口在 66 帧对账里完全不可见。

**布局：**

```text
u8   当前格 X
u8   当前格 Y
u8   分层房间标志
i32  随机种子
u8   普通副本标记（A21 默认 2）
u8   其后一个未命名字节
i32  房间状态值（默认 1）
u8   房间状态标志（首次进入 1）
i32  房间地图号
u8   actor 条数 n
n ×  {
       u16  模板序号
       i32  包内索引
       u16  运行序号
       i32  code
       u8   等级
       u8   类型      0..3 怪物，5..8 AI 角色
       u8   标志 0
       u8   标志 1
       i32  额外状态
       u8   A21 追加
     }                                            ← 每条 21 字节
u8   预生成掉落条数
u8   深渊迷雾标志
u8   可骑乘对象分组数
u8   队伍成员索引（单人 0xFF）
```

**actor 从房间的地图文件来，不是副本文件。** `.dgn` 只说哪一格用哪张图，图里才写站着什么：

- `[monster]` 一段是**连续多条**记录，每条 `code 等级 类型 x y z ? ?` 八个整数 + 两个引号词。
  新手副本后面几间房一段里就有四条、五条，按"一段一条"读会把除最空的房间外全部读少。
- `[ai character]` 每条 `code x y z` + 两个引号词 + 两个整数。**等级不在地图里**，在这个角色
  自己的 `.aic` 的 `[minimum info]` 里：一个引号名，然后第 5 个整数就是等级。

**运行序号**是客户端事后指认 actor 的名字——它在 `CMD 0x0027 DIE_MONSTER` 里回的就是这个数。
A21 每个房间从 1..60000 随机取起点（沿用旧服 `get_rand_int(60000)`），目的是避免快速退本重进时
和客户端手里残留的 identity 撞号。本仓改为从本局种子和房间地图号推导，效果相同且不用存计数器。

**实测对账（2026-08-26）：** 同一客户端、同一副本 10000、同一间房 61000，本仓与上游的
`START_MAP` 都是 65 字节，**差异只有随机种子和序号基数**，两者都是每局自取的值：

| | 上游 | 本仓 |
|---|---|---|
| actor 条数 | 2 | 2 |
| actor 0 | seq 75，code 61670，等级 1，类型 0 | seq 6093，code 61670，等级 1，类型 0 |
| actor 1 | seq 76，code 461，等级 80，类型 5 | seq 6094，code 461，等级 80，类型 5 |

code 61670 是地图声明的怪物，461 是 `aicharacter/swordman/aganzo_tu/aganzo_tu.aic`（阿甘左），
等级 80 取自它的 `[minimum info]`。

### 2026-08-26（二）：预生成掉落块，房间可破坏物的内容

`actor` 表之后那个 `u8` 不是恒零的填充，是**房间里可破坏物所含物品的条数**，每条 19 字节：

```text
u8   对象序号（房间内声明顺序，从 0）
u16  地面物件号（从 1 起）
u32  itemTemplateId
u32  实例值
u16  耐久
u8   强化类型
u16  强化值
u16  扩展
u8   扩展
```

**注意与 `NOTI 0x0026 DIE_MONSTER` 的掉落记录不是同一形状**：那边每条 48 字节，多一个掉落组 id
和两段留白。同一件事，两帧写法不同。

**内容由两处声明合成，缺一不可：**

- 房间的 `.map` 的 `[special passive object]`，每条 `code x y z ? [item] 组号 数量 -1 -1 -1`
  （5 个整数 + 一个引号词 + 5 个整数）。只有引号词是 `[item]` 的才产出东西。
- 副本的 `.dgn` 的 `[special passive object item]`，是一串组：`组号 ? 条数`，其后 `条数` 对
  `(itemId, 权重)`。**组可以声明 0 条**——新手副本第三组就写作 `2 -1 0`——所以这一串必须按
  计数读，不能按固定步长切。

耐久取自物品自己的 `[durability]`，与角色创建时穿上的那几件同源。

**判据。** 参照会话（魔枪士，副本 10005）第三间房 61032 发 63 字节：1 个 actor + **1 条掉落**，
`objIndex=0 ground=1 item=14400 耐久=25`。14400 是残破的牛皮护肩，其耐久正是 25，而该角色
此后确实把它穿在了 15 号槽上。本仓在鬼剑士副本 10000 的第二间房 61001 发 126 字节、同样 1 条、
同样 `item=14400 耐久=25`——两个副本经各自的表取到同一件物品。

**这一条是卡关的直接原因（2026-08-26 实机）：** 该房间清空后客户端连发两次
`CMD 0x00BF 00 02`（剧情暂停开始）而**再不发 `01 02`（结束）**，此后只剩心跳。教学在
"拿到这件道具"这一步等一件永远不会出现的物品。反证：魔枪士副本前两间房**不声明**可破坏物，
上游那两帧就是 23 字节零掉落，客户端照样走过去了。

**这一条不是"打箱子才掉"（2026-08-27 更正）。** 落地时机**完全由客户端自己的脚本决定，
服务端在那一刻一帧都不发**。两份抓包各指一次：

- 鬼剑士 61001：四条 `CMD 0x0027` 打完之后（玩家说是上路第二只死的那一下），中间服务端只回过
  剧情暂停的 `NOTI 0x00AA` 和 `CMD 0x04DD`，随后客户端就发 `CMD 0x002B` 取地面 1 号。
- 魔枪士 61032：那间房**一只怪都没有**（只有一个 APC），地面 1 号照样在，玩家直接捡走了。

**这两条不是同一张图，触发条件也不一样——教学副本按职业分了六套。** `Tutorial/` 下的六个
`.dgn` 迷宫尺寸、房间数、哪间房声明掉落各不相同：

| 副本 | 档案 | 迷宫 | 房间 | 声明掉落的房间 |
|---:|---|---|---:|---|
| 10000 | `Tutorial.dgn` | 3×2 | 4 | **(1,1) 61001** — 4 怪 + 1 条（item 14400） |
| 10001 | `Tutorial_timegate.dgn` | 7×1 | 6 | 无 |
| 10002 | `Tutorial_timegate2.dgn` | 8×1 | 7 | 无 |
| 10003 | `Tutorial_atslayer.dgn` | 8×1 | 7 | 无 |
| 10004 | `Tutorial_knight.dgn` | 5×3 | 7 | 无 |
| 10005 | `Tutorial_Demonic.dgn` | 4×2 | 5 | **(2,1) 61032** — 0 怪 + 1 APC + 1 条（item 14400） |

所以「第二张图是打怪还是开物件」确实因职业而异：10000 把掉落放在第二间且那间有四只怪，
10005 放在第三间且那间一只怪都没有，其余四套根本不声明掉落。

能跨图成立的只有服务端那一半：**在 `START_MAP` 里把它声明出来，并给它一个房间内唯一、重访
不变的号——之后何时现身、由什么触发，都在客户端那边。**

**这张表也解释了本次会话反复踩同一个坑的成因。** 参照会话跑的是 10005：它前两间房**一只
actor 都没有**，所以「actor 表恒发 0 条」与它逐字节相同；它那间有掉落的房**只有一个 APC**，
所以「每条都写包内索引 0」也与它逐字节相同。拿 10005 的抓包当判据，10000 上的这两个缺陷一个
都照不出来。

### 2026-08-26（三）：地面物件号是客户端后来指认这件东西的名字

上一节把「地面物件号」记作「从 1 起」，那时它只是照抄参照帧的一个数。同日实机之后它有了意义：
玩家拾取时发的 [`CMD 0x002B GET_ITEM`](../client-to-server/0x002B.md) **只读两字节，就是这个号**。

于是它有两条约束：

- **同一间房内互不相同**——否则拾取请求指认不出是哪一件；
- **同一间房被重新描述时不变**——玩家走出去再走回来，客户端手里那个号还得对得上。

本仓因此把它定为**房间内按声明顺序数，从 1 起**，而不是像上游那样从一个整局递增计数器取。
上游 `PassiveObjectDropProjectionService` 把掉落登记进 `run.Drops` 字典、按 `SceneSlot` 分配，
本仓则每次重新从档案读房间、只在运行状态里记「哪一号已被拿走」。两种做法都满足上面两条；本仓
这一种不需要为一间房存一份掉落表。

**剔除在编号之后。** 已被拿走的那一条从表里去掉，但不重排剩下的号——先按房间的完整声明编号，
再滤掉拿走的。否则玩家拿了第二件之后，第三件就会改叫「2」。
### 2026-08-26(四):重访的房间是空的

**同日实机。** 玩家从 Boss 房走回上一间房,本仓把**整屋怪原样重发了** —— 而且序号和第一次进来时
完全相同(61002 两次都从 22670 起,Boss 房两次都从 4087 起)。客户端手里那批号刚被标记成死的,
现在又被当成活怪发过来。

上游有一个单独的重访构包器 `BuildStartMapRevisit`,写的是 **actorCount = 0、extraCount = 0** ——
固定 23 字节的空房间。这是对的:副本的门在房间清空前不开,所以能被重访的房间一定是已经清空的。

本仓改为重访时 actor 表与掉落块都发空。线级实测:第一次进 (1,1) 是 126 字节 / 4 个 actor / 1 条
掉落,走回 (0,1) 是 **23 字节 / firstEntry=0 / 0 个 actor**,再回 (1,1) 同样 23 字节。

**代价是:重访时地上没捡走的东西够不着了。** 上游也是这样。运行状态里"哪一号已被拿走"仍然记着,
所以不会重复发放。归档见 [a21-room-rules-and-leaving-20260826](../../patterns/data/traces/a21-room-rules-and-leaving-20260826.md)。

### 2026-08-27(五):包内索引是 actor 在**同类里**的位次,不是填充

**上游读法。** `DungeonNotificationBuilder.BuildStartMap` 的 actor 循环里,这个 `i32` 是
`monster.PacketIndex ?? (isApc ? apcIndex++ : normalIndex++)` —— **两个独立计数器**,以
`Type >= 5` 分界:怪物一路数,AI 角色另起一路数。本仓此前每条都写 0。

**为什么一直没暴露。** 新手副本第一间房 61000 正好是「一只怪 + 一个 AI 角色」,两者各是**自己
那类的第 0 个**,写 0 恰好是对的。第二间房 61001 有四条,才第一次分得出真假。

**实机症状(2026-08-27,玩家对照上游后报告)。** 第二间房的**上半场没有怪** —— 按地图声明那里
本该站两只 61359 —— 而箱子里的牛皮护肩已经躺在地上了。地图 `[monster]` 段的坐标解释了「上下
半场」:

```text
61670 1 0 517 426 ...   ← 下半场
61359 1 0 518 222 ...   ← 上半场
61670 1 0 608 426 ...   ← 下半场
61359 1 0 654 229 ...   ← 上半场
[special passive object] 37183 736 219 ...   ← 箱子也在上半场
```

四条 actor 都声称自己是第 0 个,客户端只留下了其中一条;教学里「打完这两只再开箱」那一步于是
没有可等的东西,直接推进到了发物品。

**逐字节对账。** 同一客户端、同一档案,上游 2026-08-27 那次跑完整教学发的 61001 房 `START_MAP`
是 126 字节;本仓按同样的 actor 表与掉落表构包,**只差三个字节** —— 偏移 42 / 63 / 84,正是第
1、2、3 条 actor 的包内索引低位:

| offset | 上游 | 本仓(修前) |
|---:|---|---|
| 42 | `01` | `00` |
| 63 | `02` | `00` |
| 84 | `03` | `00` |

这一帧现在有回归测试逐字节钉住（`DungeonEntryCodecTests`）。

**实机验证（2026-08-27）：** 改完之后玩家把鬼剑士教学（副本 10000）从头跑到尾——第二间房上路
那两只 61359 正常出现，牛皮护肩在打完之后才落地，四间房与通关全程没有卡点。**本节到此闭合。**

**顺带:种子是**房间**的,不是本局的。** 上游对每个新房取一次
`ServerRandom.Next() & ~0x40000`,四间房四个不同的值;本仓此前整局只发一个。改为由本局种子与
房间格子推导——重访重发同一间房仍得同一个值,这是上游靠缓存房间实例得到的性质——并照抄那个掩码。
**`0x40000` 这一位对客户端意味着什么没有读出来**,能说的只是上游从不把它置位。

归档见 [a21-start-map-actor-index-20260827](../../patterns/data/traces/a21-start-map-actor-index-20260827.md)。

### 2026-09-18：actor 等级投影的当前来源

今天修正了副本/房间 PVF 对怪物等级的解释：新 Cell 创建时结合副本基准等级、
房间的绝对/相对等级声明确定 actor 等级；`START_MAP` 再投影已解析的值，
不把“房间写零”直接当成 0 级怪物。此次变更有 PVF 解析、房间规则和编码器
回归测试；此前玩家观察到组队时低级角色收到 2、9 点经验，只是发现错误的症状，
**还没有修复后的 A21 成对 `START_MAP` / 击杀经验帧与客户端等级显示记录**。
因此本节是当前服务端投影来源，不提升为 `ClientVerified`。

### 2026-10-07：地图资源与 cell 身份分离（CurrentImplementation）

`START_MAP` 的 mapId 来自本局 cell 已选资源，不再取自布局的固定坐标/mapId 字典。
同一 MAP 被不同 cell 使用时，actor 序列基数加入 cell 坐标；回访仍使用原 cell 和既有空重访投影。
字节布局未改；详见 [结构规则](../../../Document/DungeonStructureRules.md)。本次变更的客户端验收待补。

### 2026-10-09：特殊对象怪物模板投影（UpstreamReference / CurrentImplementation）

21字节actor行布局不变。MAP内联特殊对象的monster子项使用：templateOrder=u16原父对象序号，packetIndex=i32原子项序号，flag0=1，flag1=原父对象序号。空对象及item/trap/quest子项仍占其原索引；模板行不递增普通monster/APC的MAP索引计数。actor sequence仍由Cell统一分配，运行死亡账本与此一致。

依据为上游`DungeonActorTemplateProjector.AppendSpecialPassiveObjectTemplates`与`DungeonNotificationBuilder`，新回归保护索引与flags。根特防御21314声明APC10409及30个对象monster模板。此模板扩展尚未实机验收，不升级原有普通教学房间的ClientVerified范围。

怪物资源解析改为typed token游标，保留dummy/NPC/精英尾部/条件及来源；dummy仍占普通MAP索引但不进入普通清房、经验、奖励或任务击杀结算。详见 [声明重构](../../../Document/MonsterDeclarations-20261009.md)。
