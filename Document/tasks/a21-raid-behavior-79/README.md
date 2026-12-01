# A21 安徒恩攻坚对象动作核查

## 任务契约

以 [Issue #79](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/79#issuecomment-7240508954) 和 `origin/main` `d51f0f5b3` 为基线，核查现行 A21 是否有合法 Raid 对象能发出 `CMD 0x0296`，以及 `NOTI 0x0247` 的场景匹配、控制者和受众。只有合法触发、动作及受众均有依据时，才登记和实现同步。攻坚实例、当前 `DungeonRunId`、房间和对象控制权都应纳入验证。交付本地提交和隔离验证，实机由用户安排。

[#386](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/386) 已合入同频道攻坚招募、编组、两阶段推进、重入和结算。A21 已实测 CH200、招募编组、开团、首轮黑雾清图和一次复活。[集中验收记录](../anton-raid/delivery/acceptance.md)

**裁定为现行内容未启用，仅保留探索记录**。四个既有 CMD 回执均已登记于主线编码路径，本轮补齐目录索引。[记录 #485](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/485) · [既有回执和团本目录](../../../protocol/catalog.md#2026-11-19-安图恩攻坚a21-招募主流程已实测)

## 资源与现行入口

| 只读档案 | Script.pvf SHA-256 |
| --- | --- |
| ClientStore `dev` `content:0.3.3-dev.1` | `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2` |
| ClientStore `release` `content:0.3.2` | `E1F3A25C93502708D499283CF7A6B8840EDB39C354CEB09CCB9E1133F3C123F2` |
| A21 参照客户端 `content:upstream-ref` | `8FA275A3FC91B482D66A2DCD744ACF3D309BA95EADC23BBBB0C209E9C2DEDFD7` |

**ContentStatic / Confirmed**。三份档案分别读取 `65,398` 个 `.act` token 脚本，各找到四处 `[RAID DO HAVIOR]`，均位于 `passiveobject/actionobject/monster/<变体>/phase1/strongleg/raid_1/action/raid_1_basic.act`。这四处都位于 `[TRIGGER]` 块，检查符号 `30=1`，同文件另有受击后写符号 `30=1` 的本地脚本分支。

| 变体 | 文本参数（目标模板，动作） | `passiveobject.lst` 中目标模板所在资源 |
| --- | --- | --- |
| `anton` 团队 | `15400, 1` | `Anton/Phase2/Black_volcano/stone_pt/chain_attack/chain_attack.obj` |
| `anton_awakening` 觉醒 | `19481, 1` | `Anton_Awakening/Phase2/Black_volcano/stone_pt/chain_attack/chain_attack.obj` |
| `anton_normal` 普通 | `15400, 1` | `Anton/Phase2/Black_volcano/stone_pt/chain_attack/chain_attack.obj` |
| `anton_quest` 任务 | `61212, 1` | `Anton_Quest/Phase2/Black_volcano/stone_pt/chain_attack/chain_attack.obj` |

每份档案的四个 `strongleg/raid_1/raid_1.obj` 都存在，`passiveobject/passiveobject.lst` 给这四个源文件登记的模板数均为零。`etc/raid/raid.lst` 将 Raid 0 指向 `Anton.etc`。按其两阶段的 `[DUNGEON INFO]` 和各 DGN 的 `[map specification]` 解析出 14 个 Raid DGN、72 个地图模板。三份档案的这些 DGN 和地图脚本均无三个目标号的直接整数 token。黑色火山是 DGN 219，地图为 `19200`–`19205`。编号 `15400` 的目标文件有本地动画、声音及限时销毁声明，单凭文件存在无法判定其当前场景是否生成或能执行请求动作。

`etc/raid/anton.etc.symbol` 三份均无符号 `30`。在 `passiveobject/`、`monster/`、`map/`、`dungeon/`、`etc/raid/` 的 token 脚本及档案 UTF-16 文本中，对 `raid_1.obj` 字面引用的检索没有命中。上述 token 脚本中与 `30` 相邻的 `[RAID SET SYMBOL]`／`[CHECK RAID SYMBOL]` 只出现在该四份脚本。此范围覆盖直接声明，运行时拼接路径或临时生成仍需另证。现有火山屏障记录对应符号 `110`，见[火山屏障回验边界](../anton-raid/delivery/acceptance.md#两份参照实现复核)。

**用途判断 / High**。源对象复用天空之城的 `Map/BreakableObject/SkyCastle/Spiner.img`，并声明召唤怪物 `[INDEX] 1`、`[LEVEL] 1`，其中 `monster/monster.lst` 的 `1` 是 `Goblin/Goblin.mob`。加上源对象缺少模板登记、脚本键错拼及 Raid 符号缺席，符合留存的对象同步测试脚本。错拼的原始意图未知。正常攻击有各自的生成路径，例如 `monster/newmonsters/anton/phase2/blackvolcano/five/action/attack_5.act` 用 `[CREATE PASSIVEOBJECT] [INDEX] 15400` 直接创建目标模板。该 `.mob` 的 PVF 名称为「魔刹石伊弗」。

复核时可先用 `Tool/PvfProbe` 的 `files '/strongleg/raid_1'`、`dump` 和 `lst passiveobject/passiveobject.lst 15400` 检查单点，再用 `Dfo.Pvf.PvfArchive.OpenScript` 对 `.act` 的 Identifier token 按 `[raid do ` 前缀做大小写无关匹配，以 `passiveobject.lst` 的全部行反查源路径。地图扫描从 `anton.etc` 的 `[DUNGEON INFO]` 取编号，从 `dungeon.lst` 取 DGN，解析每段 `map`／`boss` 后跳过两个坐标，再经 `map.lst` 取地图脚本。

## 证据边界

- **ClientStatic / Confirmed**。A21 的标准解析键、构包分支及场景内接收行为已复核。六字节请求没有来源对象实例、团号、Run 或房间字段。请求取本地控制的脚本源对象，通知按目标模板号查询场景。这两处对象身份须独立核实。[CMD 0x0296](../../../protocol/game/client-to-server/0x0296.md#2026-11-30-a21-脚本解析入口) · [NOTI 0x0247](../../../protocol/game/server-to-client/NOTI-0x0247.md#2026-11-30-a21-接收分支)
- **CurrentImplementation / Confirmed**。`AntonRaidRegistration` 没有注册本对。邻近的 `RaidSortie` 能判定攻坚实例、阶段代次、编组和当前 Run，`ChangeShieldAsync` 还验证在场会话及合法符号。它们可作为未来校验的基础，源对象的原生控制权及通知受众仍无可复用的已证规则。[RaidSortie](../../../Server/src/Dfo.Server.Application/Raids/AntonRaidDomainService.Combat.cs#L406) · [攻坚注册](../../../Server/src/Dfo.Server.Protocol/Game/AntonRaid/AntonRaidRegistration.cs)
- **WireCaptured / Unknown**。现有 `ClientEvidence/traces`、协议样本目录及 #386 招募、交付留存日志未找到可以归属于现行资源自然触发的帧对。#386 的实际验收场景也没有覆盖这个动作。[集中验收记录](../anton-raid/delivery/acceptance.md#合并验收边界)
- **UpstreamReference / Hypothesis**。本地 ServerS4A21 `5ea893b60` 的 `RaidHandler.HandleRaidDoBehavior` 要求 8 字节，校验在团且攻坚中，发送 CMD ACK 后按全团转发。它没有提供 A21 六字节体、合法源对象和运行实例对照。台服 70 期资料 `Script.20130704.pvf`（`7D136C6A…`）没有 `etc/raid/` 路径，该历史档案无对应入口可供对照。普通与觉醒安徒恩由 #78 跟踪，旧双人 Raid 和 CHN 活动资源按其各自玩法边界保留。[参照流程](../anton-raid/research/02-upstream-progression.md) · [A21 资源边界](../anton-raid/research/04-jp86-protocol-client-pvf.md)

## 验收边界

本对协议无需专项实机。将来若取得合法装载与自然触发的原生样本，可从源对象控制权、当前 Run、房间及收件范围重新判断。#386 的复活黑雾、孵化及火山屏障、重入表现和两阶段翻牌仍以既有集中验收记录为准。跨频道等待增量 `0x02EA`、申请审批和迁移失败 `0x02F6` 属独立范围。[集中验收记录](../anton-raid/delivery/acceptance.md)

## 自动验证

用现行 `dev` PVF 跑四个测试项目的 `FullyQualifiedName~AntonRaid`，共 29 项通过。Application 17、Protocol 10、Infrastructure 1、Persistence 1。持久化用例由工作树专用 `TEMP` 创建临时 SQLite 库。这轮未起 Host 或客户端，也未分配监听端口。

`check-server-documentation-sync.py` 自检通过。全仓对账从基线的 786 项报告降到 782 项，差集仅为本轮登记的 `0x0294`、`0x0295`、`0x029B` 和 `0x029D` 四个回执。余项与基线相同，包括脚本只在 Protocol 扫常量，无法解析 Data 项目里的消息枚举。
