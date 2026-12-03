# 适正地下城通关活动与达标领奖（#530）

[Issue #530](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/530) 位于 [#547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 19 项。远端 `main` 和工作树基线均为 `6352d39b21a419f3f3a3a1788d1590beac0ec2b0`。Issue 开放，无评论、阻塞依赖和对应交付 PR。已合入的 [#139](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/139) 提供活动框架。

## A21 原生客户端与内容

**ClientStatic / Confirmed。** 条件活动窗口编号 `0xD5`。RVA `0x020D4A54–0x020D4A65` 用窗口事件类型索引已领取状态，传入单档显示逻辑。该逻辑在 `0x020D4391–0x020D439B` 把类型 `6` 映射到 DSTR `21834`（通关指定次数的适正地下城）。点击领奖会在 `0x020D19E5–0x020D19F5` 把窗口类型和所选档位传给构包器。旧活动列表中的 `condition event window` 链接见下表，当前日服列表中的可达性仍待实测。

| 阶段 | 已有证据 | 当前缺口 |
| --- | --- | --- |
| 开放和入口 | dev PVF 的 `event/(r)eventlistwindow.evt` 条目 `10000`、`event/(f)eventlistwindow.evt` 和 `event/eventlistwindow.evt` 条目 `130` 指向条件活动窗口，均为 2013 年档期。`NOTI 0x0310` 的 A21 接收器无正文读取，登记固定客户端事件。 | 当前日服 `EVENT_INFO` 条目或其他触发源、`0x0310` 的实发时点及可见效果。运营条目 ID `10000` / `130` 和领奖类型 `6` 分属不同字段。 |
| 选图和资格 | dev PVF 的 `event/conditioneventchkdungeon.evt` 声明 `[apply level]` 为 `17`，并有 368 个排除图值、20 组世界地图等级三元组、14 组指定地下城等级三元组。DSTR `21831` 提及 `EVENT` 标记，`21832` 描述 06:00 日切和每日一次。[`NOTI 0x0274`](../../../protocol/game/server-to-client/NOTI-0x0274.md) 的客户端名单会使选图显示排除提示。 | 当期实际参与等级、地图表覆盖顺序、动态排除阈值及适用角色或账号。文案所述日切仍需同一期实帧关联。 |
| 通关与达标 | [`NOTI 0x010C`](../../../protocol/game/server-to-client/NOTI-0x010C.md) 可更新单个 `u16`；[`NOTI 0x00EA`](../../../protocol/game/server-to-client/NOTI-0x00EA.md) 写条件活动的达成和领取状态；[`NOTI 0x02CD`](../../../protocol/game/server-to-client/NOTI-0x02CD.md) 接收数值加布尔标记并查询专属对象。 | 登录、通关、达标和领取时分别发送哪些帧、`0x02CD` 两个字节的真实业务值，以及这些路径是否同属现行档期。 |
| 逐档领取 | [`CMD 0x0103`](../../../protocol/game/client-to-server/0x0103.md) 原生按钮发送 `u16 type + u8 tier`。成功回执更新已领状态并按重复组显示物品。RVA `0x020D07C5` 的 DSTR `21669` 约束按顺序领取。 | 当前日服可发奖表、实际背包／邮箱投递、失败和重复领取的状态投影。 |

**ContentStatic / Confirmed。** 三份 A21 PVF 的两个 `event/conditionevent*.evt` 解码内容一致。`event/conditionevent.evt` 的 `[id]` 为 `6`，六条 `[condition match]` 的档位与目标值均为 `1–6`。六条奖励分别解析为档位 1 的 `2660671×70`、档位 2 的 `400320029×1`，以及档位 3–6 的 `10005393`、`10005394`、`10005397`、`10005398` 各一件。第二档的物品位于国服周年戒指路径，后四档位于国服准点活动物品路径。这些定义能证明档位表与客户端类型 `6` 相容，实际日服发奖仍缺启用证据。同包还留有 `etc/conditionevent.etc`（`[id] 3`）和 `etc/conditionevent.evt`（`[id] 4`），不可用同名资源覆盖现有六档数据。

**WireCaptured / ClientVerified：Unknown。** 本仓 `protocol/patterns/data/traces/`、对应协议的 `samples/` 和已归档 `ClientEvidence/traces/` 未找到可归属 #530 的同一期帧或玩家验收。`CMD 0x0310` 等同号异族报文属于其他功能。

复核输入如下。

- A21 `DNF.exe` SHA-256 `1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`。指令读自 `ClientEvidence/dumps/dnf-dump-20260922-194214-883-23144/DNF-memory-rva.bin`，SHA-256 `AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D`，基址 `0x00400000`。本节地址为 RVA。
- `ClientStore/mounts/dev/content/Script.pvf` SHA-256 `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`。`release` 为 `E1F3A25C93502708D499283CF7A6B8840EDB39C354CEB09CCB9E1133F3C123F2`，`DNFClient-A21-upstream` 为 `8FA275A3FC91B482D66A2DCD744ACF3D309BA95EADC23BBBB0C209E9C2DEDFD7`。用 `Tool/PvfProbe` 逐包比对，并用 `stackable/stackable.lst`、`equipment/equipment.lst` 解析六档物品。
- `dstr.dat` 经 `Tool/ClientStringPatch/patch_sao_strings.py` 的读取函数复核。dev SHA-256 `DA151F228267746221F13F598A388479266A8ABF21A0AB542E62753EB5DF43D7`，upstream SHA-256 `60E9857773831B341BAE0D490FCAEAF0AF184B9776717E2FCF293E1BC7F92F10`。两份的 `FILE/104/1042` 相关日文资源一致。

## 台服 70 与上游服务端

**70Reference / Confirmed。** `Research/1995chen-dnf/other/等级补丁/70/df_game_r`，SHA-256 `CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7`。以下为 ELF VA。`0x085B0E61` 检查参与者适正标记，`0x085B0EC0` 对角色计数加一，随后用条件类型 `2` 调 `ProcessCheckStepUp`。`0x08335566` 检查 RepeatEvent `0x71` 及配置类型，`0x083355E6` 按通关数推进达成档位并发计数／达标信息。`CUser::SendConditionEventInfo` 在 `0x0868190F–0x086819A1` 发 NOTI `0x00EA`，依次写入条件类型、达成档位和已领档位。角色计数按 `event_dungeon_clear.charac_no` 持久化。`0x082223A6` 的旧 CMD `0x0107` 读取 `short + byte`，调用 `0x08334850` 检查类型相符、达成足够、请求档位等于已领加一，再发物品或溢出邮件并推进领取档位。A21 的条件类型 `6`、领奖 opcode `0x0103` 和计数 NOTI `0x010C` 与 70 的类型 `2`、`0x0107`、`0x010B` 有版本差异。RepeatEvent `0x71` 和旧错误码均只作参照。

**上游参照。** `ServerS4A21/Server`（`Network/Core/PacketTypesA21.cs` 和 `PacketTypes.cs`）与 `Research/third-party-s4a21-v3.3/decompiled/DfoServer` 的精确协议名检索只命中枚举，未找到这组条件活动的发送、接收或奖表绑定。反编译版另有 `DungeonSettlementHandler` 和 `RecommendDungeonClearStatsService` 给 `DailyAttendanceAnytimeService`、`TotalAttendanceService` 提供账号日／周计数。其签到用法和 70 按角色累计的条件活动有各自的状态及投递路径。它们都无法补出日服 #530 入口和档期。

## 主线覆盖与实现边界

**CurrentImplementation。** 主线 [`DungeonRecommendation`](../../../Server/src/Dfo.Server.Application/World/DungeonRecommendation.cs) 是普通推荐范围判定，结算按现行模块发布每日挑战、周签到、幸运星和公会贡献。`ProtocolModule` 与协议注册表中尚无此活动的 `CMD 0x0103` 及 `NOTI 0x00EA/0x010C/0x02CD/0x0310` 实现。同号的 [职业变更 CMD](../../../protocol/game/client-to-server/0x0310.md) 已有独立实现。没有发现 #530 的旧候选分支。#91 下已合入的托管活动框架能够承接后续专用声明，周签到和每日签到均无须作为前置合入。

取得同一期证据后，在活动领域登记真实运营 ID 和期次，使用 [托管活动](../../ManagedEvents.md) 现有入场和刷新投影。活动规则读取确认过的 PVF、排除条件和计数作用域。按已提交清图事件与副本实例去重，使用升级前角色等级。把达成和已领档位归于活动，由领奖命令在同一玩法事务内验证档次、投递奖励并保存领取状态。根据原始帧接入专用进度投影与拒绝。当前交付收录可复核的协议和内容证据，运营身份、通关规则和奖表的同一期绑定仍待取证。

## 用户接手取证和验收

1. 有实际启用该活动的参照环境或归档会话时，先用同版 A21 trace 客户端记录选角入场、活动开启前后、点活动列表入口及进选图界面的时刻。同步保留 `NOTI 0x006C` 中的活动条目以及 selector `0x00` 的 `0x0310`。记录点开的标题和是否出现条件活动窗口 `0xD5`、`EVENT` 标记。没有启用来源时先补这一步的参照样本。
2. 用等级不低于 17 的测试角色，分别完成一局带 `EVENT` 标记的图、一局同等级无标记或在排除表内的图。记录 `dungeonId`、世界地图、入场与结算等级、是否组队／练习和清图时刻；采集 `NOTI 0x00EA/0x010C/0x02CD/0x0274` 及窗口状态。用一次进图后退出或练习作反例，再测同一合格图多次触发的排除变化。
3. 从零进度跨过首档及下一档，点击首档，保存 `CMD 0x0103` 的请求、同族回执和背包或邮箱差分。达标前、跳档、重复点或重登后再点均记录请求有无、回执和物品数。原生按钮若拦截重复点击，随后由隔离的服务端自动测试覆盖重复请求和并发拒绝。
4. 用同账号另一角色重登并对照跨 06:00 前后的进度与可领状态，确认计数及已领档位作用域。待运营 ID、配置与通知关系确定后，在独立临时库和空闲端口复验同样的开启、清图、达标、发奖、重复拒绝和关停路径。

## 本地验证

`PvfProbe` 用 .NET SDK `10.0.302` 构建通过。三份 PVF 的两个脚本逐段比对一致，六个奖励物品 ID 可解析。针对已登记的 A21 内存镜像复核 SHA-256，并断言窗口类型分支、点击构包、领奖回执、通用进度及两条专用通知的七段指令。新增本地 Markdown 链接均可解析，四份协议的生成区保持原样，协议对账工具 `--self-test` 通过。

全量协议对账在任务树和基线均退出 `1`，输出逐字一致，共 `833` 条既有诊断，包含无法解析 `ClientMessageType` 枚举注册项。此次交付的独立检查验证了新增链接和协议人工区，没有执行活动运行或 A21 实机验收。
