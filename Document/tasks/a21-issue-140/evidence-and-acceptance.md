# #140 随机深渊证据与实机取证

## 裁定

**当前状态为延期。** A21 选图提示把 Lv70 门槛用于**地下城等级**，并说明组队通关会提高下次遇到深渊派对的机会。客户端关注度界面、两个标量写入入口和深渊房坐标消费已有静态证据。随机触发、关注度发放与消耗仍缺原生 A21 的实机时序。

| 问题 | 当前证据与裁定 |
| --- | --- |
| 门槛限制对象 | **ClientStatic / Confirmed，文案语义。** 开发版和上游参照 `dstr.dat` 的 FILE/102、ID 25038 文案一致。精确落到 `[basis level]`、`[minimum required level]`、`[recommended level]` 或其他字段仍为 **Unknown**。现行普通准入用角色等级和 `MinimumRequiredLevel` 作比较，这个角色准入检查有独立用途。[关注度界面](../../../protocol/game/server-to-client/NOTI-0x00CF.md#a21-队伍深渊关注度) · [现行准入](../../../Server/src/Dfo.Server.Application/World/DungeonAdmissionDomainService.cs) |
| 关注度通知与生命周期 | **ClientStatic / Confirmed。** `NOTI 00CF` 与 `NOTI 001B` 的 offset 0 写同一客户端关注度。两条入口和界面路径在人数 ≤1 时清本地值。实际发送时机、组队资格、等级差、结算增量、累积上限、触发消耗、主动深渊是否消耗、换队、踢人、交接队长、断线重登是否保留为 **Unknown**。[实时写入入口](../../../protocol/game/server-to-client/NOTI-0x00CF.md#a21-队伍深渊关注度) · [选图写入入口](../../../protocol/game/server-to-client/NOTI-0x001B.md#a21-深渊关注度初始投影) |
| 随机房间与 APC | **ClientStatic / Confirmed。** 建图先比对通知带入的房间坐标并检查本地深渊标记，随后读取 `RandomHell.etc`。b1 VA `0x01745786–0x017457A2` 把 `0x019E7BA0` 的返回值传给组查询。后者遍历八个成员槽位，对解析出的角色对象取虚表 `+0x360` 返回值的最大值，初值为 1。将该值解释为队内最高角色等级是 **ClientStatic / High**，等级 accessor 的虚调用链待闭合。这个查表步骤发生在房间坐标匹配之后。随机入场如何决定、该表重复档如何选择、APC 三元组与 `001D/02A7` 的随机路径实值为 **Unknown**。[房间坐标](../../../protocol/game/server-to-client/NOTI-0x001C.md#a21-深渊房间坐标) · [02A7](../../../protocol/game/server-to-client/NOTI-0x02A7.md) |
| 运行时证据 | **WireCaptured / ClientVerified 待取证。** 查询 ClientEvidence 的归档目录及可检索日志，未找到能关联普通选图、通关后关注度、队伍变化及一次成功随机深渊的样本。#71 的 `030E` 深渊结束、`0431` 增益候选各有独立语义，`0413` 是活动路径候选。保留原有结论。[父议题记录](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/71#issuecomment-7240507969) |

## 内容核对与对照样本

- 开发内容 `content:0.3.3-dev.1`，`ClientStore/mounts/dev/content/Script.pvf` SHA-256 `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`。同挂载的 `dstr.dat` SHA-256 `DA151F228267746221F13F598A388479266A8ABF21A0AB542E62753EB5DF43D7`。
- `DNFClient-A21-upstream` 的 `Script.pvf` SHA-256 `8FA275A3FC91B482D66A2DCD744ACF3D309BA95EADC23BBBB0C209E9C2DEDFD7`，`dstr.dat` SHA-256 `60E9857773831B341BAE0D490FCAEAF0AF184B9776717E2FCF293E1BC7F92F10`。原生 `DNF.exe` 与用于指令核对的 b1 镜像是不同文件，[协议页](../../../protocol/game/server-to-client/NOTI-0x00CF.md) 记录 b1 身份。
- 两份 PVF 的 `etc/randomhell.etc` 都可读出 11 个等级段，分别为 1–54、55–60（四段）、61–65、66–70、71–75、76–80、81–85、86–86。这些是房内查组的资源候选。仅凭表项存在，无法判定低等级地下城可触发，也无法判定低等级资源已废弃。
- 下列档位可用来核对地图显示、角色准入与随机资格。表中数值源自开发版 PVF，ID 92/93 也用上游版逐项复核。候选地图的 `[hell dungeon]` 标记与实际允许随机仍需分别取证。

| 地下城 | `[minimum required level]` | `[basis level]` | 在实机中的用途 |
| --- | ---: | ---: | --- |
| 92 雾都赫伊斯 | 66 | 69 | 两字段都低于 70，作为低侧对照 |
| 93 阿登高地 | 67 | 70 | 两字段跨线，用于定位门槛口径 |
| 70 格兰之火 | 70 | 73 | 两字段都在门槛上或以上，保留可进图但未触发的样本 |
| 62 哥布林王国 | 70 | 70 | 特殊模式负对照候选，实际资格待查 |

复查时把 `PVF_ARCHIVE_PATH` 分别指向上述档案。从仓库根运行 `dotnet run --project Tool/PvfProbe -- dump etc/randomhell.etc 30000`，以及 `dotnet run --project Tool/PvfProbe -- lst dungeon/dungeon.lst 93 30000`。把 93 替换为表内其他 ID 即可读取对应脚本。[PVF 读取入口](../../../Server/src/Dfo.Server.Infrastructure/Content/PvfDungeonDefinitionSource.cs)

## 当前实现与延期解除条件

- **CurrentImplementation。** `CMD 0010` 经选图 CMD 与 `DungeonEntryRoutingDomainService` 处理。活动、塔、镜像和循环等路径先分流。进入普通分支前，`DungeonEntryDecisionDomainService` 只把请求模式 1 判作主动深渊，其余判作普通。随机方法独立返回 `HellUnavailable`，当前分流不可达该方法。[路由](../../../Server/src/Dfo.Server.Application/World/DungeonEntryRoutingDomainService.cs) · [判定](../../../Server/src/Dfo.Server.Application/World/DungeonEntryDecisionDomainService.cs) · [主动与随机领域入口](../../../Server/src/Dfo.Server.Application/World/HellDungeonEntryDomainService.cs)
- **CurrentImplementation。** `PartyService` 持有真实/虚拟队伍身份和成员关系，真实 `PartyKey` 跨队长交接保持，成员退出和重组经过该 owner。`DungeonRunStore` 用队伍标识持有与废弃本局快照，通关服务用 run/room 身份打开结算，已有共享深渊房、波次和奖励路径。关注度是新事实，须先确认跨局及跨队行为再定所有权和持久化。若证实按队伍实例跨局延续，应由现有队伍 owner 管理其生命周期，并在已提交的全队通关事实处单次记账。未来入场判定在规则/领域层运行，命中后由共享 run 冻结方案。协议层只负责投影和投递。[队伍 owner](../../../Server/src/Dfo.Server.Application/Parties/PartyService.cs) · [共享副本](../../../Server/src/Dfo.Server.Application/World/DungeonRunStore.Entry.cs) · [通关事实](../../../Server/src/Dfo.Server.Application/World/DungeonClearDomainService.cs)
- **70Reference。** `Research/1995chen-dnf` 的 `504b4a3721dea6eb151d3fd536549ba3edbcdeeb` 下，70 ELF 路径显示最终随机入场人数为至少两人，还检查角色与地下城等级差、队伍等级差。通关更新 Party 标量，主动和随机入场会消耗，`0xCF` 投递该标量的比例。这套门槛、消耗及比例是 70 的取证结果，A21 对应项仍须确认。[70 指令记录](../../abyss-research-20261007/70-reference.md)
- **上游与第三方参照。** [#140](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/140) 记录 ServerS4A21 历史锚点 `c20dba5fa52c2faf4b5087a3b477676be8434e8f`。本轮只读核对 HEAD `1870c85860375f7232a022b6b1b98e78cf840e4f` 的 `DungeonEntryHandler.cs:2690`，仍从主动请求 flag 写 `run.HellMode` 并要求非教程和深渊图。第三方 `Research/third-party-s4a21-v3.3/decompiled/DfoServer/DfoServer.Network.Handlers.Dungeon/DungeonEntryHandler.cs:1717` 也由主动 flag 写入。两者源码检索的 `HELLPARTY_VALUE` 命中为协议枚举，相关入场、结算路径未发现随机判定与通关累计。可用这些环境复现主动路径；需要另外确认具备随机深渊的 A21 参照环境。[既有上游对照](../../abyss-research-20261007/upstream.md)
- **解除延期。** 需要明确授权扩大范围，以及能裁决字段与资格的 A21 证据。至少取得一个普通选择后成功遇到深渊的正样本、门槛字段的分界样本、关注度变化与队伍生命周期样本。概率、累计规则、上限及消耗若无法从受信实现或可控差分确认，应继续列为 Unknown，或由用户明确裁定本服自定义规则。后续验收还须覆盖全队同步与一次结算、失败回滚、普通准入和主动深渊扣票回归。

## 实机取证顺序

用户指定测试时间后，为 A、B 两个独立账号准备同一 A21 版本下可进候选图的角色，先用可进入 92/93/70 的高等级角色；依次引入等级差和第三名角色 C。确认服务端版本、PVF/资源哈希、图号、难度、频道和两端的抓包配置。使用独立客户端和测试环境。若需使用当前玩家数据，先核实活跃服务实际数据库路径，再由 SQLite backup API 取一致副本。准备日志与独立空闲端口。

1. **本仓对照。** A/B 组队，关掉主动深渊，普通进 92 和 93，各通关并正常返城。再进 70 复查。预期走普通入口和正常结算，深渊票不扣。记录 `0010` 模式、`001B` 前 8 字节、`001C/001D`、疲劳与两人背包变化。随后在已解锁、票足的 72 或 77 主动进图，核对两端同一深渊房和约定扣票。让 B 缺票重复主动申请，预期拒绝，A/B 的门票和疲劳不因该拒绝被扣。这个对照可以在本仓执行。
2. **原生正样本。** 在已知支持随机的参照环境，固定 A/B、难度和地图，关闭主动按钮，保存选图、每次通关、返城、重入前两端关注度及双向帧。先用 70 类候选中已证实支持随机的图取得一次正触发，再同条件试 92 和 93。对照 `001B` 首量、`00CF` 的 selector/type、长度、值及两端收件时机，同时记录 `0010` 请求、ACK、`001C/001D/02A7`、坐标与实际出现的柱/APC/结算。若 92 或 93 的实际资格有疑问，先核对模式和地图支持。若 93 在未开主动深渊时出现正样本，则可排除直接以该图最低准入等级 67 作 Lv70 门槛。若只能得到若干未触发样本，保留次数和状态，继续把随机资格列为 Unknown。
3. **生命周期。** 在可重复累积的同一地图上，每次恢复相同起点后单独做一项：队长交接、A 退出、队伍由两人变一人、加 C、解散后 A/B 重组、正常下线重登、断线回归、主动深渊后再看关注度。逐项保留变化前后截图及 `001B/00CF`，核对剩余队员和离队员各看到什么。比较正常通关、主动退出、被拒绝入场和随机命中后的值；关注度界面变 0 的单个截图只覆盖界面。
4. **资格和结算。** 重复单人、同级两人、等级差队伍及一个非普通模式。对每个正样本记录两端共享坐标、难度、房间/APC、完成与奖励，并重登核对物品及进度。可控制一个候选字段而保持其他条件时，成对抓取边界实帧。无法确认分界时保留候选字段和差分记录。
5. **留证。** 截图使用队长和队员的时钟或同一事件编号对应到双向帧。注明原服或本仓、角色等级与队伍座位、地图 ID、脚本字段、模式、阶段、是否命中与数据变化。保留日志原件在 ClientEvidence，协议落盘只取去标识化样本；若抓包器缺 selector 或零正文记录，补服务端发送日志或客户端读取跟踪。[抓包边界](../../../protocol/evidence.md#抓包的两个盲区会伪造出矛盾)

当前参照分支尚无成功随机路径，第二至四项需要具备随机能力的 A21 证据来源。第一项是本仓回归，等待授权时段执行。

## 隔离服实机记录（2026-11-29）

- 两个 86 级角色来自同一份线上 1123 存档。暗黑圣战图 73 的首次普通双人通关，实验账本由 1.00 增至 7.90。
- 固定投影 80 后，双端运行态读值均为 80，用户在城镇关注度提示看到「高」。[客户端显示条件](../../../protocol/game/server-to-client/NOTI-0x00CF.md#a21-队伍深渊关注度)
- 第二局从普通选图进入图 73，隔离服以固定的候选值 63 和抽值 63 命中，成功入场后实验账本降为 1。用户进入了可正常进行的深渊并通关，服务器记录两位队员完成结算。该次实机覆盖固定命中进入现有深渊房，原服真实概率与消耗规则仍待确定。
- 两端第二局各收到 810 字节的结算正文，22 字节尾部均为零，用户看到关注度回到「无」。隔离修正版已补写同一个关注度字段，编码差分只改变 22 字节尾部的首个 `u32`。随后已切换隔离服复测。[结算字段](../../../protocol/game/server-to-client/NOTI-0x0023.md#a21-通关结算深渊关注度)

- 修正版再测暗黑圣战，固定候选值 63、抽值 64，服务端记录未命中。双人普通通关一次，实验账本由 1.00 增到 10.30，仅记一次。两个 666 字节结算帧的 22 字节尾部均以 `50 00 00 00` 开头，用户确认关注度仍显示「高」。此项 **ClientVerified** 覆盖结算投影的 80 测试值，原服累积及命中规则仍待确认。

## 自动核对

- .NET SDK `10.0.302`。Application.Tests 使用 dev PVF，选跑 `HellDungeonEntryTests`、`DungeonEntryFailureBoundaryTests`、`DungeonPartyOwnedRunProtocolTests` 和 `PartyServiceTests`，79 通过，0 跳过。覆盖普通/主动模式分流、主动入场费用及失败回滚、真实 PVF 主动深渊房准备、队伍身份及多人退场等当前行为。
- Protocol.Tests 选跑 `ManualHellEntryCodecTests`、`DungeonEntryCodecTests`、`PartySelectDungeonHandlerTests` 和 `SelectDungeonHandlerTests`，124 通过，0 跳过。覆盖主动/普通投影及选图拒绝等现有行为。
- 本轮使用工作树内的构建输出与测试夹具。验证范围为既有行为和静态资料，A21 动态验证按上述顺序等待授权时段。
- 全仓协议文档对账脚本自检通过。对当前文档和起点提交的 catalog 运行实际对账，两次报告逐字一致，均有 726 项既有解析及注册覆盖错误。对本次 7 份文档另做新增相对链接与人工区检查，并比对生成区与基线内容。
