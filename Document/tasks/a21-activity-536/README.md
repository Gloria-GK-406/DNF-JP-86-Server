# 成长装备专题活动（#536）

[#536](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/536) 是 [#547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 47 项。任务起点为 `6352d39b2`，2026-12-07 已变基到主线 `3a82fc34d`。Issue 开放，无评论、关联 PR 或登记的前置依赖。两条专用协议由本任务分支实现。

活动走原生 HUD 领取和兑换窗口。系统邮件发当前 EVT 指定的自选礼盒 `10002510`，玩家用原生开箱窗口选择武器。开箱与登记该装备 UID 在同一事务完成。配置券属于另一组装备，强化和永久化沿用本服分点兑换，并采用 2013 券 `10002509` 对 28 把武器的配对。

## 候选玩法

| 环节 | 首版规则 |
| --- | --- |
| 开放 | 托管活动 `2105` 默认关闭。GM 设置有效期和每次通关点数后启用。选角先发活动列表再发状态，客户端的 HUD 路径据活动键注册按钮 1046。 |
| 领取 | 活动开放时，已进入游戏的角色可以请求领取，每账号每期一次。系统邮件发到请求角色，发信与登记待开箱同事务。邮件和礼盒到本期截止。 |
| 选取 | 在邮箱收取礼盒后，按 PVF 的开箱条件，用原生自选窗口从 28 把武器中选 1 把。开箱角色和武器 UID 成为本期的进度对象，武器期限沿用本期截止。装备穿戴沿用 PVF 条件。 |
| 进度 | 登记角色穿戴所选武器完成消耗疲劳的推荐普通地下城，每次默认得 5 点。按 run ID 防重，每个游戏日最多 5 次，点数上限 200。 |
| 强化 | 回城，把登记武器卸回装备栏后点第一个兑换动作。扣 5 点，强化至至少 +11。重复操作拒绝。 |
| 永久化 | 完成强化阶段后，持有满 200 点并把登记武器卸回装备栏，点第二个兑换动作。扣 200 点，原位换为对应永久模板，保留 UID、品级和强化。 |
| 期末 | 活动关闭后停止进度和兑换。未转换的装备由既有期限机制按截止时间处理，永久装备可保留。新期次单独记录资格与点数。已有参与的期次锁定起止时间，每次通关所得点数可继续调节。 |

2013 年玩法资料提到单账号限领、推荐地下城进度、+11 后用点数永久化。2015 年另一期加入独立奖励及锻造券。首版采用 2013 配对、A21 EVT 的参加门槛及通关上限，并自定直接发武器、每次 5 点和 5／200 点的分段消费。未取得与当前 PVF 组合一致的官方配置或原生录像。[2013 更新内容存档](https://blog.51cto.com/u_16099324/8879613) · [历史玩家攻略](https://www.51yue.net/news/thread/20151123/6697126.html) · [2015 年另一期报道](https://games.sina.cn/gzone/dnf/2015-11-09/details-ifxkniup6251363.d.html?vt=4&wm=2226_2495news)

## 实机演练

1. 使用本地分支构建并创建隔离新库，或先用 [DbMigrate](../../DatabaseSchemaMigration.md) 将隔离副本升至 v70。服务端和 ClientStore trace 客户端使用同一份 PVF。现有演练环境使用 `1123` 隔离副本，频道、游戏、登录和 GM 分别监听本机端口 53601、53611、53680、53681。
2. 用 50 级以上角色从 HUD 领取，去邮箱收取 `10002510`，在消耗品栏或快捷栏打开礼盒，选择一把角色能穿戴的武器。确认领取后只收到一封邮件，开箱消耗礼盒并发出武器。重复领取和同账号换角色领取均应被拒绝。隔离环境已配置每次通关 **50** 点。
3. 穿戴所选武器完成一次当前等级的推荐普通地下城。检查点数 50。回城卸下武器，在进度窗点击第一个兑换按钮，确认余额 45 和武器 +11。重复点击后余额和装备保持原值。
4. 重新穿戴后再完成四次推荐地下城。当天第 5 次有效通关应达到 200 点。回城卸下武器，点第二个兑换按钮，确认变为对应永久模板，UID 与 +11 保留。正常退出重登，核对资产和进度。
5. 留存两个窗口的按钮文案与双向帧。若窗口仍显示 PVF 中两张券的旧说明，请记下显示与实际效果。若按钮缺席，先对照活动门控和 HUD 原生绑定，再记录失败时停在哪个界面。默认 5 点模式另验第 6 次、次日重置、卸下武器以及非推荐副本。

## 服务端边界

活动身份、期限和启停复用[托管活动](../../ManagedEvents.md)。[活动领域](../../../Server/src/Dfo.Server.Application/Events/Features/GrowthEquipment/GrowthEquipmentDomainService.cs)通过统一邮件入口发礼盒，`event_growth_equipment` 中 UID 为 0 表示已发礼盒、待选武器。原生 `0x00A0` 开箱事务校验期次和选项，扣礼盒、发武器并登记 UID。已登记的旧短剑记录继续有效。通关去重复用 `event_consumed_runs`。永久换型发清槽再补同槽。协议见 [CMD 0x03E1](../../../protocol/game/client-to-server/0x03E1.md#2026-12-04-本地候选) 和 [NOTI 0x03E3](../../../protocol/game/server-to-client/NOTI-0x03E3.md#2026-12-03-状态读取与活动入口)。

**入口显隐。** A21 客户端在 `0x00F73387` 按活动键 2105 注册 HUD 按钮 1046，点击路径在 `0x00F8CE20` 再检查该键。用 dev PVF 检索 NPC 列表的 `[open visible event]` 和 `[event open]`，均未发现键 2105 的 NPC。名称相近的星月兔 `20186` 使用键 247 和商店 1297。#536 的启停通过活动列表 `0x006C` 和状态 `0x03E3` 投影，停用时移除 2105 并清除状态。实机要检查保持在同一城镇时的 HUD 刷新，以及切区和重登后的显示。

## 自动验证

[隔离宿主回归](../../../Server/tests/Dfo.Server.Host.Tests/Game/ManagedEventBaseline/GrowthEquipmentPlayTests.cs)经 GM HTTP 设置期次，用生产解包、命令总线、出站编码和 SQLite 验证领取及两阶段兑换。通关测试以隔离副本夹具打开已完成事实，再走生产通关命令。覆盖停用、余额不足、未穿戴、非疲劳图、重复上报、第五和第六次通关、换日、UID 保留、重登及期末。使用当前 dev PVF 另外确认临时和永久模板均能解析到主手槽。

GM 前端 202 项、相关宿主 47 项与数据库迁移 88 项通过。旧协议对账脚本无法解析现有 `ClientMessageType` 枚举方式，本次新增请求同样报告两条解析错误。生产注册、请求解码和出站回包已由宿主回归执行。原生 A21 客户端的窗口和真实素材文案尚待演练。

2026-12-07 变基后，活动宿主回归 34 项、SchemaOwnership 4 项、DbMigrate 94 项通过。回归检查同一连接上的停用与重启，并检查换型后重登仍为同 UID 的永久装备。`1123` 隔离库从 v55 迁移到 v70，`quick_check` 通过，235 个角色及账号物品槽与快照一致。登录网关验证通过，活动在隔离服务端已生效，每次通关 50 点，角色保留未领取状态。

首次实机观察到 A21 领取窗口提示每账号仅能领取一次，但确认后未收到物品，隔离库无登记。使用相同 PVF 的真实领取回归重现了发放事务中的 `[grade]: duplicate field`。装备读取器现在跳过 `[level linear ability]` 内的范围字段，保留根部品级。修正后，真实 PVF 回归确认首次领取写入限期短剑，重复领取被拒绝，原物品 UID 保留。已部署版本的客户端领取仍需复验。

新版随后在暗黑城赛丽亚房间（城镇 2、区域 0）返回了两次 17 字节的 `0x03E1` 拒绝回执。实际领装备是个人操作，原判定误用了共享城镇可见状态。现改用角色在城镇中的站位，保留在线和活动占用检查。真实 PVF 回归现从私人赛丽亚房间发起，并核验首次发放和重复领取。两次实机回执来自服务端出站日志，暂未取得原始客户端实帧。

**首次投递方式。** 70 服的 `GiftGrowthWeaponBox` 和 2015 年国服的玩家实录均为系统邮件发礼盒。A21 的 EVT 指定礼盒 `10002510`，其 `[booster selection]` 声明选择一把武器，开箱有 50 级门槛。真实 PVF 回归覆盖邮箱收取礼盒、错误选项拒绝、合法选项开出 `100330503`，以及该武器计分、强化和永久化至 `100330539`。[2015 年玩家实录](https://jingyan.baidu.com/article/cbcede07137c9b02f40b4de0.html)

首次领取的服务端规则为活动开放且该账号本期无领取记录。真实 PVF 回归让低等级、非鬼剑士、已离开城镇且有活动占用的角色完成首次领信，并核对同角色重复请求和同账号换角色请求均拒绝。A21 的 HUD 和开箱门槛仍由客户端内容与现有开箱逻辑执行。

**进度窗口显示。** A21 实机的红叉出现在主背景控件位置。dev 与 upstream 的 `ui/event/chn_growthequipmentevent_2013/chn_growthequipmentevent.xui` 中，控件 201 的 `ImagePack` 均为空占位 `<0::>`，现有素材包包含 `Interface2/event/event_2013_growthEquipment/growthEquipmentEventWindow.img` 的第 0 帧。隔离测试组件 `content:a21-536-ui.1` 只修正该引用。用 `PvfPackageContentRepair.Engine.ReplaceText` 派生并读回，721,185 个 PVF 文件条目中只有该 XUI 发生变化。

**点数门槛。** 2013 年 11 月 22 日体验服实录中，角色持有 1 点时，+11 强化券显示还差 4 点，时限变更券还差 199 点，对应门槛为 5 点和 200 点。补齐背景后的 A21 实机在 100 点时显示还差 00 点和 100 点，与客户端差额读法一致。历史截图中的强化券提示和 PVF 的 `10002508` 一致，当前 A21 EVT 给上方按钮配置的是另一期的 +5 锻造券 `10005937`。历史实录确认门槛，兑换前后是否扣点仍待实证。[2013 年体验服实录](https://dnf.17173.com/content/2013-11-22/20131122234721477_all.shtml)

## A21 客户端与现行素材

**ClientStatic / Confirmed。** A21 原版 `DNF.exe` SHA-256 为 `1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`。反汇编使用登记的 `ClientEvidence/dumps/dnf-dump-20260922-194214-883-23144/DNF-memory-rva.bin`，SHA-256 为 `AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D`。以下客户端地址均为 RVA。

| 玩家步骤 | 已确认的来源与边界 |
| --- | --- |
| 发现入口 | `0x00F73387`–`0x00F733B3` 查活动键 `0x0839`（2105），命中后以 `0x0416` 调用 HUD 信息按钮登记。动作 `0x0416` 在 `0x00F9B03F`–`0x00F9B04D` 绑定 `0x00F8CE20`，诊断名为 `FUNC_INFORMATION_BUTTON_TYPE_GROWTH_EQUIPMENT_CHN`。`0x00871460` 还检查本地活动配置对象。当前 A21 客户端实际显示时机与日历链接待验证。 |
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
| **主线实现** | [普通装备成长切片](../../../Server/src/Dfo.Server.Protocol/Game/EquipmentGrowth/EquipmentGrowthRegistration.cs) 和 [龙跃武器 PR #286](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/286) 使用 `0x01E1/0x01E2` 等常驻路径。基线无 `03E1/03E3` 专用接线。现有锻造内容源排除带 `[reinforcement usable item list]` 的定向券，通用固定锻造券路径不能直接承接 `10005937`。 |
