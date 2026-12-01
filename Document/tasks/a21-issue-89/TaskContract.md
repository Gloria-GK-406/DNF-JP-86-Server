# #89 A21 佣兵远征

基线为 `origin/main` 的 `d51f0f5b367f137ff3db275be73098bd74918fa8`。
范围为同账号角色的远征名单、派遣、占用、提前召回、到期领取和奖励。
账号内支援兵 #411（主线合并提交 `d1e437181`）和公会租用 #389（`9412ff7c4`）各自处理。
依据为 [Issue #89 正文](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/89)与
[A21 分类更新](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/89#issuecomment-7240511299)。

## 本轮验收与结果

后续确认按账号内的收菜小游戏落地。正式候选支持本人派遣、全体出战逐角色处理、持久倒计时、提前召回和到期结算。
占用仅约束远征内的重复派遣。角色出战不连带组队、进图或装扮限制，支援和公会佣兵沿用各自系统。
时长、可用地区、金币和掉落配置来自现行 `etc/mercenary.etc`；按实际完整小时及所选时长倍率结算，使用基础奖励档。
游戏规则采用本项目已试验的候选口径，原日服装扮加成及额外倍率保留为研究项。
领取在同一 SQLite 事务消费指派并投递系统邮件，复用官方邮件附件、编码和在线提醒。到期前的领取请求不消费指派。

在指定工作树内核对 A21 客户端、现行 PVF、抓包、70 和上游。入口、协议和资产规则闭合后才接入远征状态；
缺关键证据时交付可复核记录和实机取证步骤。实机由用户另行安排。

**本轮提交协议证据。** 已查到 A21 按角色构包及批量入口的代码、非空名单读取、派遣和召回应答、客户端到期转换。
已存档的抓包覆盖 `0x01BA` 空名单和入场线序。后续实机已打开佣兵页并触发派遣，角色占用及资产结算规则仍待核。
生产代码、数据库 schema 与版本号均无变动。

原生入口及后续实机样本见 [用户测试记录](user-test.md)。

| 证据 | 当前结论 |
|---|---|
| ClientStatic / Confirmed | [查询与名单](../../../protocol/game/client-to-server/0x01BA.md)、[派遣](../../../protocol/game/client-to-server/0x01BB.md)、[召回与领取](../../../protocol/game/client-to-server/0x01B9.md) |
| WireCaptured | [参照入场帧 #112、#124–125、#147–148](../../../protocol/patterns/data/traces/a21-reference-entry-bytes-20260825.md)，以及[本仓入场帧 #21–22、#89、#101–102](../../../protocol/patterns/data/traces/a21-live-entry-20260825.md)。已查阅仓库和 ClientEvidence 抓包归档，未找到非空名单、远征派遣或召回样本。 |
| ClientVerified | [冒险团实机记录](../adventure-group/)确认选人和城镇的冒险团投影，远征全过程待验。 |
| CurrentImplementation | `34f7a5b6a` 已让 [查询 CMD](../../../Server/src/Dfo.Server.Protocol/Game/MercenaryInfo/GameMercenaryInfoCommand.cs) 按登录账号取值。查询和 [选角入场](../../../Server/src/Dfo.Server.Protocol/Game/SelectCharacter/SelectedCharacterStateMessageFactory.cs) 复用同一个空名单编码。主线尚无远征状态、派遣／召回注册或奖励入账。 |

客户端证据来自原版 A21 `DNF.exe`（SHA-256 `1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`）的两份
`ClientEvidence/dumps/<目录>/DNF-memory-rva.bin`，基址 `0x00400000`。

| 镜像目录 | SHA-256 |
|---|---|
| `dnf-dump-20260922-194214-883-23144` | `AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D` |
| `dnf-dump-20260831-083553-079-22620` | `9B24CC177E489CDCAA0A2B27E742ACEF5C45FFBD0C89EDB5AFE8D61C0121E459` |

## PVF 与资格边界

用本仓 `PvfProbe dump etc/mercenary.etc 50000` 直接读取下列档案，三份完整文本输出一致。

| 档案 | PVF SHA-256 |
|---|---|
| ClientStore `dev`，`content:0.3.3-dev.1` | `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2` |
| ClientStore `release`，`content:0.3.2` | `E1F3A25C93502708D499283CF7A6B8840EDB39C354CEB09CCB9E1133F3C123F2` |
| `DNFClient-A21-upstream/Script.pvf` | `8FA275A3FC91B482D66A2DCD744ACF3D309BA95EADC23BBBB0C209E9C2DEDFD7` |

- **时长。** 基准单位 3600 秒，时长表依次为 2、6、24、168、336 小时，对应倍率 1.3、1.2、1.2、1、0.9。派遣成功路径按回包的时长索引读取本地配置，乘基准秒数后启动倒计时（RVA `0x01184323–0x01184385`）。
- **地区与等级。** `[competition area]` 按出现顺序的 world map 为 `7, 12, 15, 13, 17, 19, 26, 32, -1`，门槛为 `70, 70, 70, 70, 80, 85, 85, 86`，最后一项是随机占位。首项显式 `[visible] 0`。A21 随机选择按可见性和当前候选角色等级筛选，随后发送地区索引。
- **候选角色。** 批量派遣从状态 0 的名单项取候选（RVA `0x010DD310`）。当前角色也能由单行和批量入口提交，见[实机记录](user-test.md)。用户确认本人可出战，派遣资格不得单以当前操作角色身份拒绝。PVF 最低地区门槛与参照服候选下限同为 70，已在参照服连接中观察到 70 级进名单、69 级不显示。派遣后的进图、删除与装扮规则仍待分别核实。
- **奖励。** `[level base GoldItem Prob]` 为 `70 345 225`、`80 415 225`、`85 495 225`。另有每小时默认掉率 `440`、装扮奖励表 `0→1、1→2、2→2、3→3`，各地区含 `[reward group]` 权重、提示键和物品权重。实发公式与取整仍待核。用户裁定奖励应邮寄给实际确认召回或领取的操作角色，原出战角色用于指派与回包定位。见[实机记录](user-test.md)。
- **入口。** 当前 PVF 归档内有 `ui/mercenary/mercenarysystemwindowver2.xui`、`mercenarytab.xui`、`returnrewardwindow.xui`。开发解包件的窗口定义含佣兵页，A21 原版镜像有面板单行与批量动作的真实构包调用。含 `chn_20151119_mercenary_package` 的礼包资源属于独立内容，无法证明日服面板的开放条件或奖励。选角和进城自动请求 `0x01BA` 也无法确定面板可操作性。

## 参照与待定规则

**70Reference。** `Research/1995chen-dnf` 提交 `504b4a3721dea6eb151d3fd536549ba3edbcdeeb`，
`other/等级补丁/70/df_game_r`（SHA-256 `CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7`）。
`Dispatcher_Mercenary_Competition::process`（VA `0x081DDD00`）要求用户处于状态 3。
`0x081DDD48–0x081DDD81` 仅在 `GetParty()` 非空且目标为当前角色时拒绝，单人路径进入派遣函数。
该队伍限制属于 70 参照，A21 队伍条件待证。
`CHARAC_LOAD_MERCENARY::Competition`（`0x081B3814`）先调 `Reward` 再检查派遣状态、时长和地区。
`GetCompetitionState` 按结束时间判断状态，`Reward`（`0x081B3B68`）调用金币、物品及系统邮件。

**Reference / Hypothesis。** 本地 ServerS4A21 `5ea893b6056426d3e0167963d229a2a7efb7376c`。
`MercenaryExpeditionHandler` 及 `MercenaryExpeditionBodyBuilder` 的主要包形与 A21 静态相符。
`MercenaryService` 以账号维护角色指派，支持原有指派结算后重派。它无条件拒绝当前角色，与本任务确认的单人资格有冲突。
`MercenaryRestrictionService` 用 `MercenaryRepository.IsAssigned` 拦删除、装扮修改和副本进入。
该查询按有效指派行判断，占用仍可延续到到期后结算之前。
`MercenaryRewardCalculator` 按实际经过的完整小时计早返收益并通过奖励队列发邮件。
`HandleReturn` 传入 purpose，但 `Return` 结算按时间计算，未按 purpose 限定可领取状态。
这些是参照规则。A21 客户端分别发送提前召回和完成领取，且会按 `0x13`、`0x15` 区分派遣拒绝提示，须用真实线序确认对应业务条件。

## 实机取证顺序

以下步骤用于用户安排的 A21 专门会话。同账号准备至少两个达到 70 级的角色，另备一个低于 70 级的角色。
优先捕获可用参照端到端会话，记录主动帧、请求应答和变更前后的资产。

1. 选人、进城，从冒险团打开佣兵页。记录选角与城镇的 `0x01BA`，捕获当前角色、可派角色、低等级角色各自是否显示。记录页签缺失、灰置或提示时的角色等级、地区及客户端版本。
2. 在单人城镇对当前角色选择明确地区和最短 2 小时，抓 `0x01BB` 请求、应答、列表刷新和倒计时。再以同账号其他空闲角色作对照，核随机地区、重复派遣、批量动作及组队条件。
3. 在派遣中切回选角并重登，用隔离测试角色检查登录、进图、删除确认前的拒绝以及装扮操作。到期未领取时重复检查，区分到期即解除和领取后解除。
4. 对派遣角色分别做提前召回及到期领取。提前召回应覆盖未满一小时和已满一小时，记录 purpose、应答、名单变化、邮箱、金币和具体收件角色。对应记录到期后不点击时是否自动发奖。
5. 到期领取成功后重复领取、断线重登，再核对邮件和资产只增加一次。切回查询时确认条目状态已回到待命。完成派遣与领取后的持久化和重放测试后，方可验收远征实现。

若捕获后进入实现，远征状态应以账号所属指派记录为权威，选角入场与查询共享投影。
角色占用规则接到已证实的现有业务入口。领取事务须绑定具体指派，并原子提交指派状态与奖励记录；
奖励发放复用 [GM 邮件采用的系统邮件来源](../../../Server/src/Dfo.Server.Application/Administration/OfficialMailDelivery.cs)
和 [邮箱领域](../../../Server/src/Dfo.Server.Application/Mail/MailboxDomainService.cs)。
通过 `MailBuilder.FromSystem(领取角色)` 和唯一指派投递键提交奖励，使用现有邮箱投影编码正文。
投递重试从结算记录取收件角色，验证重登或其他角色重试都不会改变收件人或多发。
提交后沿用邮箱的 `MailCreated → MailDelivered → NOTI 0x0063` 投影，在线提醒的受众为实际收件角色。

## 独立自动验证

- 以 Capstone 对两份只读 RVA 镜像核对三条请求宽度、成功应答读取、名单字符串原语、随机地区调用和客户端到期状态写入，两份通过。三份 PVF 解码内容一致，时长、地区顺序和隐藏项断言通过。
- `Dfo.Server.Protocol.Tests` 筛选 `AdventureGroupWireTests|SelectCharacterPayloadCodecTests|NoticeStateTests`，43 项通过。`Dfo.Server.Application.Tests` 筛选 `LightweightProtocolCommandFlowTests`，46 项通过。覆盖现有空名单、冒险团值、入场投影、协议分流与执行器路径。
- 仓库协议对账脚本在干净基线即报 786 项，源码解析仅扫描类和 record 的 const，无法解出 `ClientMessageType` 等枚举。加上本轮记录后，两次检查的输出哈希一致。
- 工作树根的 `Document` 与客户端路径是共享链接。文档修改写在实体 Git 工作树 `DNF-JP-86-Server/Document`，测试临时文件和日志写在外层实体目录 `.a21-89-verification`。自动验证无需启动客户端或监听端口。
