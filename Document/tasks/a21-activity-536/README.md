# 成长装备专题活动（#536）

[#536](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/536) 是 [#547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 47 项。远端 `main` 和任务起点均为 `6352d39b21a419f3f3a3a1788d1590beac0ec2b0`。Issue 开放，无评论、关联 PR 或登记的前置依赖。远端无命名含 536 的候选分支，已查 Git 历史也未发现两条专用协议的服务端实现。

原生客户端具备这个分区活动的领取和进度窗口。现有 PVF 把两张只适用 2015 武器族的券配给 2013 礼盒，两边允许的装备模板集合没有交集。活动实际发奖配置、完整状态语义和期末规则仍待取证。现阶段交付静态协议、素材对照和实机采样步骤。

## A21 客户端与现行素材

**ClientStatic / Confirmed。** A21 原版 `DNF.exe` SHA-256 为 `1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`。反汇编使用登记的 `ClientEvidence/dumps/dnf-dump-20260922-194214-883-23144/DNF-memory-rva.bin`，SHA-256 为 `AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D`。以下客户端地址均为 RVA。

| 玩家步骤 | 已确认的来源与边界 |
| --- | --- |
| 发现入口 | 信息按钮动作 `0x0416` 在 `0x00F9B03F`–`0x00F9B04D` 绑定 `0x00F8CE20`，其诊断名为 `FUNC_INFORMATION_BUTTON_TYPE_GROWTH_EQUIPMENT_CHN`。`0x00871460` 同时检查本地活动配置对象和活动管理器键 `0x0839`（2105）。`ui/event/informationbuttoninfo.evn` 有按钮 1046。当前运行时由何帧显示按钮、日历链接值、进入时点及区域限制待采集。 |
| 查看资格、领取 | 客户端 `0x008712D0` 加载 `event/chn_event/chn_growthequipmentevent.evt`。入口检查把角色等级与配置门槛比较。在初始状态和达到门槛时进入窗口 `0x01C9`，其原生资源由 `0x00B3835B` 引用。确认路径调用 `0x00B377E0` 发送动作值 0。配置门槛为 20 级，礼盒 `10002510` 本身写明开启需 50 级。账号或角色限领、领取方式和绑定资格需要实测。 |
| 累积进度、换领奖励 | 进度窗口 `0x01CA` 由 `0x00B376FD` 加载，同窗有两条发包分支，分别发送动作值 1、2。第二条分支还会比较窗口成本并按条件弹确认框。EVT 声明点数上限 200、每日通关数 5，以及两项奖励配置。哪些副本结算、每次增加多少、哪项操作消耗多少、失败时如何回显仍待差分。 |
| 重登、到期和继承 | 专用 NOTI 可更新已打开的进度窗口；其字段读法见 [NOTI 0x03E3](../../../protocol/game/server-to-client/NOTI-0x03E3.md)。重登入场推送时机、跨日重置、有限期装备绝对到期、永久转换及跨期保留范围均为 **Unknown**。物品内历史删除日期只能证明素材标注。 |

**PVF / Confirmed。** 比对了 ClientStore 的 `0.3.3-dev.1`（当前 dev 挂载，SHA-256 `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`）、`upstream-ref`（`8FA275A3FC91B482D66A2DCD744ACF3D309BA95EADC23BBBB0C209E9C2DEDFD7`）及 `0.3.5`（`DF7488963EA834BD8EC3599B421347880C0A9B46D7F250FF04284B3E12CFB112`）。三份 EVT 的上述数值一致。

- 礼盒 `10002510` 的职业选择列表共 28 个不同模板，范围为 `100330502`–`100330529`。以鬼剑士短剑 `100330502` 为例，其装备脚本使用 `[level linear ability]` 随角色等级成长，脚本范围为 1–65。
- `[upgrade item info]` 为 `10005937 5`。该物品是 +5 锻造券，`[reinforcement usable item list]` 有 58 个模板，与礼盒集合交集为 0。数字 5 是活动脚本第二列。需用扣分前后的包确认其活动语义。
- `[unlimited item info]` 为 `10005935 200`。该物品声明 `[change growth equipment]`，`[stackable action pair indexes]` 有 58 个来源及目标模板，礼盒集合与其中任何模板的交集均为 0。
- 2013 同目录券 `10002508` 的限用列表覆盖礼盒武器，`10002509` 也有从礼盒武器到永久模板的配对。它们分别是 +11 强化和限期变更，与当前 EVT 的 +5 锻造及另一组永久券是不同道具。将两张 2013 券补入活动需要先确认原生运行实际发出的道具模板与动作。
- `event/growthweapon.evt` 使用礼盒 8643／材料 8642。另有 `event/newgrowthweaponevent.evt` 和 `event/chn_event/chn_growthweapon2015event.evt`，各有自己的素材。客户端在 `0x00F90CA9` 使用独立信息按钮名 `GROWTH_WEAPON_2015_EVENT_CHN`。

**WireCaptured / ClientVerified。** 已查两条协议的样本目录、仓库归档抓包以及 ClientEvidence 的归档日志。此次未找到能绑定到活动按钮、请求族和操作时间的实帧，也未找到这条玩家路径的实机记录。样本缺席不能证明原生入口不可用。

## 70 服、上游和主线

| 来源 | 可复核的实现与版本差异 |
| --- | --- |
| **70Reference** | `Research/1995chen-dnf/other/等级补丁/70/df_game_r`（SHA-256 `CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7`）。`GrowthEquipEvent::GiftGrowthWeaponBox`（VA `0x080F7050`）通过系统邮件发礼盒，随后按账号排队保存。 `SelectGrowthWeapon`（`0x080F73BE`）绑定账号与选定角色并更新状态。 `Dispatcher_GrowthWeaponEventUseMaterial::process`（`0x081E81A4`）检查并扣活动材料再保存；`SendInfinityGrowthWeapon`（`0x080F74B2`）按活动配对改成永久模板并更新物品。 `DB_Login::GetGrowthWeaponEvent`（`0x08447EA6`）加载既有进度。此链读取 `Event/GrowthWeapon.evt`，状态出站为 NOTI `0x01B9`（`0x080F7239`），字段为 3 个 byte、int、short。A21 同号现为[已读提示状态](../../../protocol/game/server-to-client/NOTI-0x01B9.md)。70 的账号键、材料、发信和继承策略仅作参照。 |
| **上游 ServerS4A21** | 只读基线 `5ea893b6056426d3e0167963d229a2a7efb7376c`。在 `Server/DfoServer` 检索专用名称、两号、素材和状态符号；`Network/Core/PacketTypes{,A21}.cs` 有 `03E1/03E3` 枚举，未找到对应 dispatch、编码、活动状态或持久化。另有 `EquipmentGrowthCommitService` 等击杀装备成长链路。 `Network/Builders/Init/GrowthWeaponBodyBuilder.cs` 用旧名发送 `0x01B9` 字节列表，与 A21 专用状态布局不同。 |
| **CurrentImplementation** | 主线 [普通装备成长切片](../../../Server/src/Dfo.Server.Protocol/Game/EquipmentGrowth/EquipmentGrowthRegistration.cs) 和已合入 [龙跃武器 PR #286](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/286) 使用 `0x01E1/0x01E2` 等常驻路径。主线已有[活动框架](../../ManagedEvents.md)、[通用礼包切片](../../../Server/src/Dfo.Server.Protocol/Game/PackageOpening/PackageOpeningRegistration.cs)和[通关结算](../../../Server/src/Dfo.Server.Application/World/DungeonClearSettlementDomainService.cs)。`Server/src`、测试和历史均无 `03E1/03E3` 专用接线。现有锻造内容源明确排除带 `[reinforcement usable item list]` 的定向券，通用固定锻造券路径也不能直接承接 `10005937`。 |

## 实施边界

待证据确认后，由活动领域声明期次、资格、奖励映射和进度归属，协议切片负责 CMD/NOTI 和入场及刷新投影。若实测确认推荐副本通关计数，在已提交的有效通关结算上做活动资格判定和去重，累积规则由活动自身承接。领取和兑换应在同一玩法事务内变更进度和发奖，提交后投影；礼盒仍经过现有礼包流程。根据实机结果确定限期转换时对 UID、附魔、强化、锻造及绑定的保留方式。涉及定向锻造券或期限券时，应由既有装备升级或物品转换领域验证其允许模板，活动负责发放。

当前可以独立确认的是协议读写位置、入口门控和 PVF 配置冲突。领取确认会获得哪一组可消费资产、两个兑换操作的映射和成本、重登及跨期状态尚无法组成可验证的玩家路径。先取得配对样本，避免把不可用的券发进玩家背包，或使用常驻升星替代活动。活动声明、生产 handler 和数据表本轮保持无新增。

## 下一次 A21 取证

优先使用带原生配置且可正常启用该活动的 A21 环境或既有活动归档。若只有本地主线，在用户安排的隔离环境中先做入口探针，使用 ClientStore trace 配置、独立数据库、日志与端口。原生日历或按钮开启来源需通过原始入场帧基线确认。隔离探针可通过[现有 `0x006C` 活动列表](../../../protocol/game/server-to-client/NOTI-0x006C.md)送活动 ID 2105，再用 24B 全零 `0x03E3` 观察 20 级角色是否进入领取页。将偏移 0 的四字节改为 3 可对照进度页。用 `0x00871471` 和 `0x00F8CE20` 确认本地门控及实际点击。构造的状态仅供界面差分，无法证明自然解锁或发奖规则。每步记录客户端/PVF 版本、游戏时间、角色、动作和服务端实际收发的 selector、type、原始正文。

1. 同一测试账号用 19／20／49／50 级角色对照。记录缺席、不可点、打开 `0x01C9` 和可开启礼盒四种行为，保存入场及打开按钮前的 `0x006C`、`0x03E3`。从界面点首次领取，记录 CMD 0 的实帧、回执、投递容器及真正收到的礼盒编号。用同角色重复点击、同账号另一角色再点并重登，确认领用归属和去重。
2. 打开礼盒，保存选出的完整武器模板、槽、期限与强化等属性。穿戴、卸下各通过一张角色等级适配的测试副本，再用不适配副本作对照。记录每次结算通知和进度。到第 5、6 次及点数上限附近后复测，区分副本次数、点数、适用副本和单日恢复规则。
3. 在奖励窗口分别点两种按钮，采集动作 1、2 的上行与同号 S2C CMD，关联 `0x03E3` 和背包／系统邮件变更。覆盖点数不足、达标、满包与重复点击。先确认实际两张券和礼盒的模板；仅用隔离样本对匹配、非匹配装备试用，确认拒绝时无扣券。
4. 正常退出重登，跨游戏日与活动结束各对比一次 `0x03E3`、活动入口及所得装备。对照未兑换的限期装备、兑换后的永久装备、未花点数和未领券。通过装备记录和使用行为确认最终保留项，并用新期次复核领用资格。

## 本地核验

- 三份 PVF 均通过 EVT 配置、礼盒等级和模板集合交集断言。两张 2013 券均覆盖礼盒 28 个模板。
- 校验新增文档本地链接、生成区未改及主线专用协议注册缺席，`git diff --check` 通过。协议对账器自测通过，全仓对账在变更前后均为 833 条失败，本次新增记录无相关报错。
- 未启动客户端或 Host。没有生产代码变更，未运行服务端功能回归。
