# #546 泰拉碎片通关竞速排行

[Issue #546](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/546) 是 [#547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 36 项。基线 `6352d39b21a419f3f3a3a1788d1590beac0ec2b0` 与调查时的远端 `main` 一致。Issue 开放，GitHub 未登记前置依赖。[#98](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/98) 是前序竞速／追逐／海战周期，该单和现有活动盘点均未交付本排行的适用地图或计时规则。

## A21 证据及玩家路径

| 环节 | 已有证据 | 仍需确认 |
| --- | --- | --- |
| 排行窗口 | **ClientStatic / Confirmed**。活动排行窗口 `0x207` 的模式 0 载入 `DimensionsSpaceDungeon.xui`，初始化与同模式重开均可走客户端的空正文查询。通知读两段计数记录，模式 0 接收两段。[CMD 0x0268](../../../protocol/game/client-to-server/0x0268.md#a21-活动排行窗口与空查询) · [NOTI 0x0225](../../../protocol/game/server-to-client/NOTI-0x0225.md#a21-计数记录与窗口消费) | 日服 A21 由哪个入口、活动开关或角色条件打开该模式。该窗口同时供其他活动使用。 |
| 资格与地图 | **ContentStatic / Confirmed**。dev 和上游参照 PVF 的中国区 2014-09-25 内容将 `10004114`、`10004115` 指向亡者峡谷的坠落的泰拉遗迹，两种票的最低等级都是 30，获得途径分别为推荐图累计通关和商城活动。dev、release、上游参照都保留 `event/terapiececleartimerank.evt`，其中只有 `[grade info]` 的三对值 `(1,3), (2,7), (3,10)`。 | 当前 JPN 的参与人数、资格与扣票时点。等级、配票和历史期次均不能直接移作本服准入，三对值也不能直接定为排行或奖励规则。 |
| 候选地图 | **ContentStatic + ClientStatic**。dev 与 release 的 `dimension space event dungeon` 类型仅命中 DGN3524「异次元攻坚战」。DGN3524 自身最低等级 17、限制单人，和最低等级 30 的中国区资格证有差异。A21 已知独立选图标志、活动号和专用奖励线索，补查的 PVF 配置确认其九阶段破坏、目标和限时。[NOTI 0x0222](../../../protocol/game/server-to-client/NOTI-0x0222.md) · [NOTI 0x0391](../../../protocol/game/server-to-client/NOTI-0x0391.md) · [PVF 阶段](implementation.md#采用依据) | **Unknown**。需要同一 A21 会话把该图入场、通关与 `0x0225` 记录变动串起来，确认原生日服的榜单绑定。 |
| 计时、结算与发奖 | **ClientStatic / Confirmed**。同系列的 [NOTI 0x040B](../../../protocol/game/server-to-client/NOTI-0x040B.md#a21-静态复核s2c-noti-0x040b) 有专用的累计通关聊天投影，中文明确指向坠落的泰拉遗迹，日文为数字占位。 | **Unknown**。计时起止、单位、个人或组队归属、比较范围、并列、刷新与发奖均缺少可裁定的 A21 行为。累计次数通知只证明显示路径，本排行是否带独立奖励仍待采样。 |

对拍 PVF 为 `content:0.3.3-dev.1`（`a97132dda0970b3e0ce7c3de8052acf0be2664f52e26c819b1d8cb6d427cfcd2`）与 `content:upstream-ref`（`8fa275a3fc91b482d66a2dcd744acf3d309ba95eadc23bbbb0c209e9c2dedfd7`）。release 检查了排行 EVT 与对应地下城类型。中国区目录同时保留 2014-04-24 和 2014-09-25 两期物品，9 月期的普通票还可见历史补发截止时间。现有资源支持地区和期次区分。

**WireCaptured / ClientVerified。** 在协议样本、仓内协议跟踪及登记的 `ClientEvidence/traces` 文本归档中未定位可关联本玩法的查询、榜单与通关样本。部分归档省略空正文或信封族。是否开放及实际收发仍需同版对照环境确认。

## 参照服务端与主线覆盖

| 来源 | 检查结果 |
| --- | --- |
| **70Reference** | `Research/1995chen-dnf@504b4a37` 的 `other/等级补丁/70/df_game_r`，SHA-256 `cf45f4e8514c3bf560dd322c146f8441249f6c28246ec8566dcf9ebc4e1b2eb7`。用仓内 `70-inspect.py` 查询 ELF 函数符号与 `.rodata`，匹配 `tera/terra + piece`、`clear time + rank` 及 `time attack`。仅命中旧 `Sanicova::CPad::isTimeAttackSeccess` 函数，未定位本活动的资格、计时榜或发奖业务。 |
| **上游参照** | `ServerS4A21@5ea893b6` 的 `PacketTypesA21.cs` 与第三方 S4A21 v3.3 的 `CmdPacketTypeA21.cs`、`NotiPacketTypeA21.cs` 均命名这对报文。定向搜索两套服务端源码与第三方反编译树，命中枚举，未定位请求注册、榜单发送或对应活动规则。旧单体 `E:/Project/86JP@25e6f0af` 同样只有枚举，其后续泰拉计数／排名使用不同数字。 |
| **CurrentImplementation** | `origin/main@6352d39b2` 无 CMD `0x0268` 专用解码／处理、NOTI `0x0225` 投影、泰拉排行持久化或专用结算。S2C NOTI `0x0268` 已用于巨龙队伍增益卡。未发现对应的活动实现分支或已合入 PR。可继承的调查来自 `f87aac87a` 的累计通关补证和 `audit/a21-unfinished-activities@f71cb861a` 的盘点。 |

## 候选落点

补查 [首版采用依据](implementation.md#采用依据) 已定位 DGN3524 的原生破坏阶段配置。当前分支用该图做可玩的计时榜候选，规则、配置和实机演练见[首版说明](implementation.md)。原生日服启用和真实样本的边界继续按下列条件采集。

## 入口 NPC

**ContentStatic / Confirmed。** 现行 PVF 的 `npc/Dimensions_Space.npc` 是 NPC 207「异次元空间」。它的原生菜单声明 `[start dimensions space]`，入场次数显示关联 DGN3524。扫描本版 17 个赛丽亚房间 `gate_seria*.map` 脚本，未找到该 NPC 的静态点位。2016 年同名玩法的国服实录把入口放在赛丽亚旁边，2014 年的旧期活动使用亡者峡谷。当前候选采用赛丽亚房间动态点位。[2016 年实录](https://dnf.17173.com/content/08312016/212350788_all.shtml) · [2014 年资料](https://www.962.net/wz/98914.html)

## 用户安排取证时的顺序

1. 准备已证启用该活动的同版 A21 对照环境和 trace 客户端，确认客户端、PVF、活动期次与地区。先在城镇走活动按钮、相关 NPC 或亡者峡谷选图的正常交互。记录看到的窗口、资格与地图 ID。若只出现 DGN3524 的选图标志，记下 NOTI `0x0222` 和后续 `CMD 0x000F`，保留地图关联为待证。
2. 登录后首次打开排行、关窗重开、换到另一活动榜再切回。留存 C2S `cmd=1,type=0x0268`、S2C `cmd=0,type=0x0225` 的完整信封与正文，以及榜单画面。需要能看到零正文的发送日志。用榜单空白与有成绩的样本对照两段计数。条件允许时，在未参赛角色上重复查询，确定榜单作用域。
3. 对同一地图记录无票或低等级拒绝、首次合法入场、正常完成、失败／超时、主动退出。合法入场后分别延长加载后到首个操作的等待和最终目标到结算的等待，用完整帧时序与界面计时确定起止和单位。记录实际扣票、完成判定、`0x040B`、`0x0391` 是否出现及奖励到账时间。
4. 用同角色更快再通、另一角色近似同分、另一账号与重登做对照。若活动确实允许组队，增加双人并保留两席的排名、离队与奖励。能跨刷新边界时记录前后榜单、既有成绩和奖励去向。活动打不开时保留失败原因、地区、期次与原始帧，后续需要原活动环境或已归档的原生样本。

## 本地复核

客户端 SHA-256 为 `1f8244d3f7309bbe2fde4299e1863a894f6b28d5707bf01732980585b20b00dd`。两份登记镜像均按 RVA 索引，反汇编基址 `0x00400000`。只读断言复核请求尾跳转、模式 0 分支及虚表、通知注册和读原语调用序列，两份结果一致。

| `ClientEvidence/dumps/` 下的镜像路径 | SHA-256 |
| --- | --- |
| `dnf-dump-20260922-194214-883-23144/DNF-memory-rva.bin` | `aaae24216e0e260afa528445775e767d104f658fd68fdad21ec7bb601b9c8a3d` |
| `dnf-dump-20260912-222635-726-46724/DNF-memory-rva.bin` | `52a9d002eb15ab6301069a954d84b77a122b9b6928f8886a1b0653054428ac72` |

`Tool/PvfProbe` 构建通过。按 `dump event/terapiececleartimerank.evt`、`lst stackable/stackable.lst 10004114`、`lst stackable/stackable.lst 10004115` 和 `where dungeon/dungeon.lst "[dungeon type]" "dimension space event dungeon"` 分别复核排行参数、资格证和地图类型。窗口资源字符串可在 `A21 NUT/分享包/rev/work/exports/exe-strings-decrypted.txt` 复核 VA `0x03225C68`。

协议对账脚本在基线和工作树均退出 1，输出逐行一致，包含 833 条既有诊断。本轮的断言、文档链接与差异检查各自验证取证和文档范围。

工作区根的 `Document` 指向共享目录，本文件位于独立服务端仓的 `Document`。以上是静态取证轮的复核记录，候选服的隔离测试见[首版说明](implementation.md#实机演练顺序)。
