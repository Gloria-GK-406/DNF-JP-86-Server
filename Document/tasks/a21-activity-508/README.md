# #508 A21 小羊牧场养成候选

[#508 农场](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/508) 是 [#547 第 29 项](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547)。任务分支 `task/a21-activity-508` 接通小羊牧场的原生入场和养成流程，普通聊天仅作诊断回退。

## 当前规则与候选边界

| 环节 | 玩法及实现 |
|---|---|
| 开放 | GM 小羊牧场 `9508` 配置期次并启用。配套 PVF 在两套共用赛丽亚房间地图放置原生入口，由 `0x006C` 同步活动显隐；没有静态入口的房间在 `SheepFarm:EnableTownNpc=true` 时保留动态回退。派生 PVF 保留原有交互、登记现有活动城镇 23:0，不复制游戏资产。 |
| 进出 | 从赛丽亚房间入场，独立账号实例，不共享城镇玩家投影；退出返回原来的赛丽亚房间，离线仍进入原来城镇。活动关闭不能新进，仍可退出。 |
| 物品 | 每账号首次打开寄24个真实棉花团 `10005976`。适正普通非练习副本完成一次发1个棉花团，账号、期次、RunId 去重；复用当前适正等级规则和结算物品投影。此掉落率为本服候选，不声称复刻当期掉率。 |
| 小羊 | 创建花1个材料，初始1级。每次喂养耗1个，10次升一级，最多11级；不清空满级小羊，不再发旧收成金币。对象 key 暂设从0起，最多8只。 |
| 扩建 | 容量2/4/6/8，扩建花20/40/75棉花团。PVF 派生版去掉无费用的第五档和不可达奖励档；原生动物编号 `3059–3068` 引用现有小羊脚本。 |
| 积分 | 创建、培养、扩建的实际材料消耗累计为积分。跨过奖励阈值时通过标准奖励邮件投递，一次一档；候选四级八只最多943分，奖表保留可达部分（20–900）。 |
| 计时 | 服务端与客户端共用 `event/farmevent.evt` 的 `[max timegage info]`（当前 600 秒）。服务端投影实际经过的秒数，不使用 GM 覆盖或比例换算。缺失或非正数时活动不可用。同一期配置下同一在线选角会话累积，一轮最多囤一次，领 `10006001` 礼盒后重新计时，按游戏日最多 18 次；换会话不累计未采样的离线间隔。 |
| 商店 | 现存 `itemshop/itemshop.lst` 119 指向萌小狼 NPC 3036，仅开放期牧场内可兑换。现存 `10006002` 需100棉花团，账号每天最多15次，现有通用商店及材料兑换负责扣料和发物品；不复制日服九周年商店货架。 |

账号期次状态存 `event_farm_growth`（主线 v95 → v96），与背包扣料、阶段邮件在同一工作单元。迁移不转换旧试验的虚拟饲料、三阶段或收成历史，也不改既有邮件和角色资产。`!farm` 可作赛丽亚房间内诊断回退，所有操作共用同一领域服务，不存在第二份奖励权威。

A21 的 `0x02BE` 动作入口和 `0x028B` 候选状态投影已接线。状态投影基于 ClientStatic 读取长度；score、计时、等级、对象 key、等级/进度两字节的业务解释仍须真实客户端确认。禁止将自建测试帧升级为 WireCaptured 或 ClientVerified。现有 PVF 的 `LongevitySymbol` UI 引用属于混合期次残留，未据此改写未知 UI 布局。


## 入场活动信息投影

2026-12-09 实机：NPC 可点击但未进入牧场。运行库显示 `event_farm_growth` 已建立账号 4 的初始状态，并寄出24棉花团；未观察到后续养成写入或城镇切换日志。现有 play 补丁虽配置 FrameCapture，却未加载帧记录插件，故不能把应用层日志当作完整线上抓包。

`FarmEvent` 原来只有托管声明与参数，公共 `EVENT_INFO` 聚合明确跳过无 `IManagedEventInfoContribution`、无定时目标的声明。补齐同一管理编号9508的公共活动信息，开放、停用、重开由已有刷新链统一投影。该编号是本服候选日历条目，**不能宣称是 A21 原生活动编号或必然满足入场门**。

A21 已登记镜像的入口回调检查内部牧场对象 key `0x32`，随后调用场景准备；同一内对象 key 在客户端对象登记路径中建立。它不同于 `EVENT_INFO` 中的活动身份，未找到证据证明应发送日历编号50。未经证实的 native ID 不加入投影。此次不改变 PVF、养成规则、入场资格或 NPC 放置，只增加公共信息及 Debug 级动作接收状态记录。实机先观察日历和 NPC 点击差异；若仍无入场请求，再继续检查场景准备的本地条件，而不是盲试其他活动编号。

**补充实机（#508 隔离 Host 42604，2026-12-09 23:51–23:53 +08:00）。** 使用已增加 `EVENT_INFO` 的构建，1123 在赛丽亚房间点击「进入牧场」仍无场景变化。服务端动作诊断只在 23:51:25.583 记录进城时 `Show: Open, state=True`，点击后无新的牧场动作或城镇切换记录。未获得完整帧记录，因此只判断未观察到动作进入领域处理，不等同于证明线上完全无包。该实验说明公共 9508 信息投递不足以修复入口。

**ClientStatic。** 入口回调经 `0x021A82D7` 进入 `0x0026ACB0`，先通过 `0x01216E50` 解析角色参数所指目标，再检查场景对象；任一步失败都可能在 `0x0026ADC7` 发送状态请求之前返回。`0x01216E50` 的目标结果只接受一条（四字节指针向量大小检查）；当前 PVF 有 3036 的定义和牧场地图位置，但尚不能证明客户端成功登记且实际找到该位置。后续隔离取证按入口回调、目标 3036 解析、场景对象准备三点拆开验证；不把猜测的日历 ID 加入生产投影。

## 跨地区赛丽亚房间入口

2026-12-10，1123 重登回到寂静城赛丽亚房间 `22:0`，出房再回来仍无入口；用户报告入口仅在暗黑城显示。同一 PVF 的 TCP 回归确认 `22:0` 开放进房时仍能投影动态 `0x027F`，不是活动 `9508` 关闭。与 [#514](../a21-activity-514/README.md#寂静城显隐复测) 和 [#510](../a21-activity-510/implementation.md#萌萌鲨显隐) 的相同场景实测相符：服务端发送动态显示不等于客户端会绘制。

候选 PVF 各在 `map/common/(r)gate_seria.map` 和 `map/common/(f)gate_seria.map` 放置一条 `3038`，沿用 `(745,255)`；入口脚本用 `[open visible event] 9508` 读取已接线的公共活动信息，仍用原生 `[enter farm] 3036` 和已验证的牧场落点。继承任一静态入口的房间不叠加动态通知。实机从 `22:0` 检查进房、出房返回、点击入场，再核对暗黑城与其他地区没有重复入口；在线停用/重开显隐仍需实机验证。

隔离 ClientStore 候选 `content:0.3.3-dev.1-lab508-static-entrance`，PVF SHA-256 `026092D205CD7B10BCDA686C006383077C77F65EB93639E5200C93A94A82ED63`。原归档内容检查缺少两套点位及显隐条件，候选检查三处均通过，归档写入验证只替换三份脚本。候选 PVF 的 `FarmWireTests` 5 项、活动开关投影 `FarmEventInfoTests` 1 项通过；其中 `22:0` 覆盖开放或关闭时登录，以及在线刷新不叠加动态入口。

## 牧场闲置闪退与成长动物映射

2026-12-10，调试版用原候选 PVF 在赛丽亚房间保持约 764 万个在用槽位。1123 进入 `23:0` 后没有提交成长操作，约 2 秒后池占用开始持续上升，约 19 秒到达 `33,554,432` 槽 / `512` 页上限，触发 `onCryptedTypeAllocFull`。扩页样本反复捕获同批小羊动画及 NPC `3039` 重建。日志和小型转储在本任务私有 `artifacts/a21-activity-508/native-preview/client-pool-20261210-105222/`，未取得官方历史现场。

**ClientStatic（A21 B1，以下为 VA）。** `0x0066C495` 按成长对象 key 从活动的动物编号表取号，`0x0066C49B` 调工厂 `0x01761A60`。`3039` 命中保留分支 `0x01761DF5`，构造 `0x005D2A10` 的旧羊类型；其 RTTI 不继承 `0x039644CC`，所以 `0x0066C4A4` 的类型转换返回空，跳过登记。客户端随更新重复构造。对未命中保留分支且存在于当前动物编号表的 ID，工厂走 `0x01762044` 的成长动物构造 `0x006C1F10`，其 RTTI 与所需类型一致。

恢复归档已声明的 `3059–3068` 顺序，在 `npc/npc.lst` 下把它们索引到现有小羊脚本，保留 `3039`、入口、落点和服务端成长存档，不扩大内存池、不替换资产。`Tool/PvfSheepFarmNpcPatch/Test-GrowthNpcMapping.ps1` 可直接读回派生 PVF 验证编号和脚本索引；TCP 回归覆盖入口与活动状态。实机以原存档中的四只羊从寂静城进入，保持不操作至少 45 秒，查看是否仍持续扩页，并确认羊可见、培养和离开重进正常。

## A21 客户端和内容

| 环节 | 当前证据 | 待确认 |
|---|---|---|
| 期次、资格与入口 | **ContentStatic。** 客户端两个归档均有 `npc/event_npc_sheepfarmgate.npc` 和 `npc/event_npc_longevitysymbol_gate.npc` 的 `[enter farm]`，参数分别为 `3036`、`3069`。两个对应 `.twn` 的区域 `0` 都声明最低等级 1、通关限制 `-1`。`farmevent.evt` 写城镇 `23`、区域 `0`，两个归档的常规 `town/town.lst` 均未登记 23，`npc/npc.lst` 也未登记 `farmevent.evt` 指定的 `3059–3068`。`3036` 在表中是普通 `WolfLee.npc`，仅凭角色参数不能确认入口或传送目标。 | 当前 A21 用哪项活动数据开放入口，入口 NPC 的实际展示和动作，资格是否按账号、角色或频道判定。 |
| 面板 | **ClientStatic。** [CMD 0x02BE 动作 0](../../../protocol/game/client-to-server/0x02BE.md#a21-农场动作) 的唯一静态直接调用者在准备交互场景后发送；[NOTI 0x028B](../../../protocol/game/server-to-client/NOTI-0x028B.md#a21-农场面板状态) 更新等级、计时和对象表。**WireCaptured。** 已归档的 `00` 发生在普通回城，参照会话未推农场面板。 | 首开、正常重入、关闭及换区时的投影顺序、初始值和入口启用条件。 |
| 创建、培养、扩建 | **ClientStatic。** CMD 同号动作 `2` 创建、`3` 培养、`1` 扩建。材料参数来自主背包槽，培养另写对象键。A21 简中 DSTR `0xA5F8–0xA606` 有小羊创建、培养、容量和扩建提示，日文 `FILE/0x68` 的同号仅有数字占位。 | 当期材料来源、目标有效范围、扣料和成长时点。用两只对象差分 UI 编号与线上键，区分本地拦截和服务器拒绝。 |
| 计时、奖励和回收 | **ContentStatic。** PVF 声明对象进度阈值、累积消耗奖表、计时礼盒和每日奖励限制。**ClientStatic。** 动作 `4` 两条面板回调均发送 `04`，用途候选为领计时奖励。 | 当前期奖励如何触发和投递，`04` 对应的实际按钮，是否另有完成动作及稳定的奖励去重键。需要首领、重复领取、跨日及重登差分。 |

客户端静态输入身份见[协议页](../../../protocol/game/client-to-server/0x02BE.md#a21-农场动作)。DSTR 取自 `DNFClient-A21-upstream/dstr.dat`，SHA-256 `60E9857773831B341BAE0D490FCAEAF0AF184B9776717E2FCF293E1BC7F92F10`。从该 PE 的 `FILE/0x66`、`FILE/0x68` 资源按 SC01 链式 XOR 解码，对照上述 ID。本文仅保留文案语义。**ClientVerified** 尚无农场玩家流程。历史 `00` 的线证只覆盖回城场景。

### PVF 与历史规则的版本差异

- `ClientStore/mounts/dev/content/Script.pvf` SHA-256 `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`，`DNFClient-A21-upstream/Script.pvf` SHA-256 `8FA275A3FC91B482D66A2DCD744ACF3D309BA95EADC23BBBB0C209E9C2DEDFD7`。`PvfProbe dump event/farmevent.evt 1200` 在两份归档输出一致。关键声明为档位 `1–5` 分别配 `2/4/6/8/10`，扩建费档 `2/3/4` 配 `10005976 × 20/40/75`，无档 `5` 费用行。计时表上限 `600`，客户端使用秒累加。计时奖 `10006001 × 1`，每日奖励上限字段 `18` 的具体计数对象待确认。
- `10005976`、`10006001`、`10006003` 均来自 `stackable/event/chn_event_20150813_sheepfarm/`。材料说明指向赛丽亚房间的小羊牧场 NPC 和生产、培养、扩建。档位和物品属于该归档的静态内容。同一 `.evt` 又引用 `LongevitySymbol` 界面与 `3059–3068` 对象列表，两套资源共存。韩服 2015 十周年确有十长生之森这一独立主题，官方规则记录全等级、账号共享和兑换用途，约束只适用于韩服那一期。[韩服活动说明](https://df.nexon.com/community/news/notice/6154) · [韩服更新记录](https://df.nexon.com/community/news/update/8799)
- 日服 2015 年 9 月 2–16 日的九周年牧场，流程为赛丽亚房间 NPC 入场，首登及每日邮件、适正地下城掉落或牧场计时获得饲料，点面板创建小羊，喂养使小羊升级，扩建增加容量。历史配置从 `5` 到 `20` 只，三档扩建费用 `20/40/75`，计时 `1` 小时。升级给纪念币邮件，喂养和扩建累计积分，跨阈值取得奖励并可用纪念币兑换。这组流程为 #508 的创建、培养、扩建、收成提供历史行为参照。当前 A21 PVF 的容量、计时、材料和奖表有实际差异，历史公告不能确定当前可用期次及线上发奖规则。[日服活动专题](https://arad.nexon.co.jp/campaign/sheep_farm.aspx) · [日服更新公告](https://arad.nexon.co.jp/news/update_view.aspx?no=6540)

## 70 服务端、上游和本仓

- **70Reference。** 读取 `Research/1995chen-dnf/other/等级补丁/70/df_game_r`（SHA-256 `CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7`）。检查 ELF `.symtab` 及二进制字符串，匹配 `farmevent`、`farm_event`、`farm` 搭配 `plant/harvest/upgrade/info`、`crop_harvest`，均无命中。在该 70 服务端样本没有找到农场分派、状态、扣料或发奖实现。个人房屋／养树属于另一套身份，详见[70 房屋参考](../../outputs/marriage-housing-20261018/reference/reference.md#5-70-版-df_game_r-与其数据库模板)。
- **UpstreamReference。** `ServerS4A21@5ea893b6056426d3e0167963d229a2a7efb7376c` 的追踪源码、SQL／配置、工具和文档按名称、数值及农场关键字检索。结果只有 `PacketTypes.cs`、`PacketTypesA21.cs` 的农场两条枚举，与其他消息族的同号项。未见农场处理器、活动声明、状态存储或奖励代码。另查该参照服调试目录 `packet_log*.txt`，仅找到 `CMD 0x02BE 00`，参照原始样本身份见协议页。`ClientEvidence/traces/` 和 A21 NUT 的主题检索未发现可对应农场玩家操作的证据。
- **CurrentImplementation。** 主线在 [UnansweredReports 注册](../../../Server/src/Dfo.Server.Protocol/Game/UnansweredReports/UnansweredReportsRegistration.cs) 下接收并只记录 `0x02BE`。候选在任务分支接通原生动作 CMD、状态 NOTI，并保留同域服务的聊天回退。开放和参数沿用 [PR #553](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/553) 的托管活动能力。原生牧场 NPC、面板、状态投影和该期奖表仍待真实客户端验证。


## 实机接手顺序

1. 用独立构建、独立数据库及 ClientStore 生成的测试客户端；服务端和客户端使用同一份派生 PVF。生成命令：`dotnet run --project Tool/PvfSheepFarmNpcPatch -- <dev Script.pvf> <新输出路径>`。启动前确认旧试验宿主、客户端和玩家库不受影响；GM 配置当前期次并启用，`SheepFarm:EnableTownNpc=true` 允许无静态点位的区域动态回退，不在 GM 设置补给时长。
2. 账号1123登录赛丽亚房间，确认入口 NPC 在启停时显隐。点击羊群牧场，观察专用牧场画面和萌小狼。若画面不动，保留点击前后追踪，重点核对实际场景入口、`0x0024` 与 `0x02BE 00`；不能只凭自动 TCP 测试宣布原生入口已验证。
3. 领取首次24个棉花团邮件，进入牧场，创建小羊，连续喂养10次，检查背包每次扣1、等级2和进度归零；检查对象 key、容量、两只羊独立进度。
4. 用 GM 隔离发物补足材料（不要改用户正式资产），分别扩建至2/3/4级，验证容量4/6/8、消耗20/40/75、积分跨档一次发奖。缺料、满级及重复线上序号不得扣料或发奖；普通重复培养点击若序号不同且有材料则是新的合法培养。
5. 达到计时条领取礼盒，立即再次提交不能重复发奖；正常退出重进保留已采样进度。打开普通推荐级副本完成一次，应增加1个棉花团，练习模式没有奖励。萌小狼商店用100个棉花团兑换已有神秘礼盒，查背包和购买限制。
6. 返回原赛丽亚房间，换同账号角色重新打开核对积分/小羊；换另一个账号不能看到相同养成数据。停期后不许操作或购买，已经在牧场内的角色仍能正常离开。

## 自动验证

```powershell
$env:PVF_ARCHIVE_PATH = '<派生测试 PVF>'
dotnet test Server/tests/Dfo.Server.Networking.Tests --filter 'FullyQualifiedName~FarmWireTests'
dotnet test Server/tests/Dfo.Server.Host.Tests --filter 'FullyQualifiedName~FarmClearTests|FullyQualifiedName~ManagedEventTypeManifestTests'
dotnet test Tool/DbMigrate.Tests
dotnet test Server/tests/Dfo.Server.Persistence.Tests --filter 'FullyQualifiedName~SchemaOwnershipTests'
dotnet test Server/tests/Dfo.Server.Application.Tests --filter 'FullyQualifiedName~CommandHandlerArchitectureTests'
```

**ClientVerified（隔离 A21）**：`1123` 从寂静城经入口进入牧场，四只羊正确显示；喂养成功，进场逾 70 秒未复现原闪退，内存池稳定在 117/512 页。用户确认主要流程无问题。计时条此前的跳涨来自测试配置将 30 秒缩放到 600 秒刻度；PR 版的 PVF 直读及真实秒数投影由隔离 TCP 验证。实机使用的是此前的加速测试配置，不把它当作 600 秒完整等待的实机证据。
