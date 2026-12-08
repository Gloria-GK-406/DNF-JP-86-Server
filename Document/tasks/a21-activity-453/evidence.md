# A21 幻影强化铁砧与活动进度

[Issue #453](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/453) · [#547 第 41 项](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547)

当前工作树通过原生城镇活动按钮领取，并在铁砧窗口提交强化。[候选规则与实机演练](candidate.md)

## 当前验收边界

取证日期 2026-12-03。独立分支 `task/a21-activity-453` 从远端 `main` 的 `6352d39b21a419f3f3a3a1788d1590beac0ec2b0` 建立。#453 为 `OPEN`，无评论或 GitHub 前置依赖。远端 Issue 时间线仅有标签和 #547 引用。主线已有 [PR #450 的静态记录](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/450)，本地全部引用及远端相关分支、PR 搜索中未找到可复用的幻影强化玩法交付。公开强化和直播走自己的房间及观众协议，不构成前置依赖。

三份现行可查 PVF 都有铁砧脚本、武器选择、专用强化表和奖励表。三份 `npc/npc.lst` 均缺铁砧 `367`，其暗黑城登记地图也无此 NPC 出场。主线尚无专用活动接线。以下记录原生路径的取证边界。

## 三方证据

| 来源 | 核对内容 | 可支持的结论 |
| --- | --- | --- |
| **A21 ClientStatic** | 参照客户端 `DNF.exe` SHA-256 为 `1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`。反汇编来自 `ClientEvidence/dumps/dnf-dump-20260912-222635-726-46724/DNF-memory-rva.bin`，SHA-256 为 `52A9D002EB15AB6301069A954D84B77A122B9B6928F8886A1B0653054428AC72`。 | 可以定位 NPC 动作、窗口操作、动画后的真实强化请求、领取候选和两个下行接收器。源地址与字段以链接的协议记录为准。 |
| **A21 ContentStatic** | ClientStore dev、release 和 `DNFClient-A21-upstream/Script.pvf`，身份见下表。比较 `npc/npc.lst`、`town/underfoot.twn` 关联的 13 个 Map 路径及可用地区变体，并对照活动与商店脚本。 | 三份都没有 NPC `367` 的登记或这组暗黑城地图中的 `[NPC]` 行。四份关键声明逐份对比相同。活动资源和静态动作仍在。 |
| **70Reference** | `Research/1995chen-dnf@504b4a3` 中的 `other/等级补丁/70/df_game_r` 和仓库脚本，另查 `Research/tw70-pvf-archive/extracted-0704` 的装备、配置和怪物摘录。ELF SHA-256 为 `CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7`。 | 70 ELF 有普通 `CItemUpgrade`、普通升级枚举和幻影塔字符串。未找到 `illusion_upgrade`、`PhantomOfUpgrade`、活动键或锤子模板对应的幻影强化入口、奖励逻辑。仅可作早期普通强化参照。 |
| **UpstreamReference** | `ServerS4A21@5ea893b` 的 `Server/`、`Docs/`，旧 `86JP@25e6f0af` 的 `Server/`，以及 `Research/third-party-s4a21-v3.3/decompiled/DfoServer` 和 `MySql`。 | 幻影专用号在 `PacketTypesA21.cs`、`PacketTypes.cs` 及 v3.3 枚举中有名称。按名称、活动键及锤子 ID 查找没有命中本活动 handler、调度或落库。可查业务是普通强化、增幅和公开强化。上游客户端 PVF 同样没有铁砧登记。 |
| **WireCaptured / ClientVerified** | 2026-12-08 用户留在暗黑城活动广场，GM 停用活动时铁砧原地消失，开启时回到原地且只有一个。两次点击旧点位均观察到开窗与关窗帧紧邻，用户报告窗口打不开。 | 显隐已实机确认。旧点位 X=1855 违反原生窗口的坐标要求。新点位、领取和强化画面继续实机复测。 |

同日更新隔离服后，实机账号 `1123` 从原生面板领签到盒并开箱。服务端只读核对只有一份签到领取记录和一份箱子附件，背包含 5 把锤子、3 个瞬移药。修正选项编号后用户确认武器到手。服务器记录使用一瓶药后落在 `2:2 (2440,290)`，库中剩余两瓶。用户报告落地没有铁砧，按 [动态 NPC 投影记录](../../../protocol/game/server-to-client/NOTI-0x027F.md#幻影强化铁砧453) 复测。

补齐瞬移后的投影和武器强化表标记后，用户确认落地可见铁砧，并将原来领取的幻影光剑强化到 +1。服务器记录同一实例扣一锤、到账一份 +1 奖励。第二次点击后只收到动画指令便发生客户端访问冲突，资源未再扣除。修复后复读实机会话，连续三次从 +1 升到 +4，余一锤，客户端仍在线，+1～+4 四档邮件附件均在。帧序见 [强化回执记录](../../../protocol/game/server-to-client/CMD-0x0050.md#幻影铁砧连续强化453)。

| PVF | SHA-256 |
| --- | --- |
| dev `content:0.3.3-dev.1` | `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2` |
| release `content:0.3.2` | `E1F3A25C93502708D499283CF7A6B8840EDB39C354CEB09CCB9E1133F3C123F2` |
| 上游客户端 `Script.pvf` | `8FA275A3FC91B482D66A2DCD744ACF3D309BA95EADC23BBBB0C209E9C2DEDFD7` |

## 玩家流程与适用期次

日服历史公告对应 2016-08-17 维护后至 2016-09-07 维护前的活动。账号领一次幻影武器，日常签到箱每天每账号领一次。开箱获得锤子和瞬移药，适正地下城也是来源。玩家在暗黑城铁砧使用锤子强化活动武器，上限 `+20`，失败归零但武器保留，附近开窗人数增加成功率。低档成功奖可重复发，高档奖励受账号限制，失败可按档返锤。历史活动由邮件发奖，并有锤子兑换商店。公告的时期和历史规则可用来设计差分场景。现行 PVF 使用 `event_1507_illusion_upgrade` 键，锤子等物品路径另带 `chn_event_20160225`，这几个名称不提供现行日服排期。[日服官方活动公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=7505)

| 阶段 | A21 已确认与待证 |
| --- | --- |
| 开放与出现 | `event/illusionupgradeevent.evt` 有 `[control panel] 10 event_1507_illusion_upgrade`，已核的七份 `eventlist`／`ingameeventlist` 入口文件无幻影条目。`npc/event_npc_illusion.npc` 有铁砧强化和商店两个动作。`itemshop/event_npc_illusion.shp` 与 `490000661` 的 `[npc teleport potion]` 都指向 `367`。RVA `0x021A8990` 的 NPC 动作 `0xB3` 创建窗口 `0x337`。现行运营排期、出场配置和潜在动态登记来源仍为 **Unknown**。 |
| 领武器与日常箱 | `etc/illusion_upgrade_rental.etc` 按职业给出武器选项。A21 日历查 `234` 后出现按钮 `0x5D`，按钮打开窗口 `0x338`。[CMD `0x02B1`](../../../protocol/game/client-to-server/0x02B1.md#幻影强化活动请求453) 发送 `(234,1,零基选项)` 和 `(234,2)`。`[daily reward]` 为箱子 `490000659 × 1`，箱子声明出锤 `490000660 × 5`、瞬移药 `490000661 × 3`。[药剂](../../../protocol/game/client-to-server/0x00ED.md#幻影铁砧瞬移药453) 按小地图 NPC 目的地构包。 |
| 开窗与选中 | [CMD `0x02B0`](../../../protocol/game/client-to-server/0x02B0.md) 上报开窗 `(1,0)`、关窗 `(0,0)`，确认前检查选中装备及可用锤子。`0x00271490` 从装备等级算下一档，确认路径拒绝超过 20 的目标档。 |
| 动画与提交 | 先发送 `0x02B0 (2,n)`，`n` 是动画重播次数。客户端在动画耗尽后重新查找锤子槽，才通过 [CMD `0x0050` method 0](../../../protocol/game/client-to-server/0x0050.md#幻影强化铁砧453) 发送目标装备和材料槽。`etc/upgrade.etc` 专用 `illusion_upgrade_event` 含 20 行、每行 19 数值。按普通表现有列定义解释时，材料 ID 列为 `10148812`，客户端实际在活动窗口查找的锤子是 `490000660`。两者的覆盖关系、实际扣量和成功率输入需要证据。 |
| 结果与关闭 | [NOTI `0x0271`](../../../protocol/game/server-to-client/NOTI-0x0271.md) 分别投影已领武器、今日已领和强化档数上界。[NOTI `0x0272`](../../../protocol/game/server-to-client/NOTI-0x0272.md) 以角色号派发场景动作，同时保留另一个活动对象字段。装备实例强化值通过 `0x0050` 回执、背包投影及重登交叉核查。EVT 定义各档成功奖及失败返锤。高档奖励的原服去重时机、同屏广播和离场清理线序仍为 **Unknown**。 |

## 原生路径的可复用边界

**CurrentImplementation**。活动启停和期次复用 [托管活动](../../ManagedEvents.md)，通过 `0x006C` 发布城镇活动入口。领取和开箱走已有活动账本、邮件和物品使用路径。匹配当前活动武器和锤子的 `0x0050` 进入幻影强化，使用活动材料、强化表及装备实例；扣锤、改级、登记发奖资格和寄送邮件在同一事务完成。客户端自己播放强化动画，同屏 `0x0272` 与旁观者状态还未接入。

## 前一轮自动验证与原生取证步骤

已构建 `Tool/PvfProbe` Release。对三份 PVF 只读核对 NPC 表、暗黑城地图、活动 EVT、专用强化表、铁砧和商店，比较结果一致。使用 dev PVF 跑 `PvfEquipmentReinforcementDefinitionSourceTests` 35 项、`EquipmentReinforcement`／`EquipmentUpgradeRuleServiceTests` 183 项、隔离 TCP `EquipmentUpgradeWireTests` 2 项，均通过。这些是当前强化基线，活动本身无运行时验收。新增本地链接和 `git diff --check` 通过。协议对账器自测通过，全仓对账输出和退出码与基线完全相同，仍有 833 条既有错误，其中入站类型扫描范围未包含定义 `ClientMessageType` 的 Data 项目。

1. 先核对有活动排期的同版档案或服务配置，取得客户端及 PVF 哈希、活动期开关、`npc/npc.lst` 的 `367` 和暗黑城出场证据。若当前档案仍无入口，先保存排期、HUD／日历及暗黑城三处的实际结果。专用实验环境的入口需要单独授权，现行三个共享档案只读。
2. 用户安排窗口后，通过 ClientStore 准备隔离 trace 双端、独立数据库、日志和空闲端口。A 为普通玩家操作角色，B 为观察者。记录同场景与跨场景 B 的通知差异。以正常 HUD／日历领武器、领当日箱、重复领取、同账号换角，再开箱核材料数量。
3. 正常走到铁砧并对照瞬移入口。开窗、选普通装备、选活动装备但材料不足、取消、再开。成功路径记录 `0x02B0`、`0x0050`、`0x0271`、`0x0272` 的方向、长度、动作时间以及 A/B 两份捕获；领取动作另记 `0x02B1`。失败路径记录强化前后装备 UID、等级、锤子、金币、保护券和邮件。
4. 有条件时用 `+5`／`+6` 档对照动画、`+9`／`+10` 对照重复奖励及换角账本，核 `+20` 上限。验关窗、离开、重登与活动结束后的普通强化边界。仅存必要的报文正文及观察，不提交账号标识或游戏资产。先补齐原生样本，再决定本服候选实现范围和后续复测。
