# #145 异界机关证据与实机采样

## 基线与配置

工作树为 `C:\Users\Gloria\.t3\worktrees\DNF\task-a21-issue-145-a5f2e1885ca41444\DNF-JP-86-Server`，分支 `task/a21-issue-145`。任务起点、`origin/main` 和 `ls-remote origin refs/heads/main` 核对时均为 `86259f8a9f072a0dd5988aae63b3fec7bc415e55`，工作树初始干净。Git 公共目录在 `E:\Project\DNF\DNF-JP-86-Server\.git`。顶层 `AGENTS.md`、`Document`、`ClientEvidence` 和 `DNFClient-A21-upstream` 指向 `E:\Project\DNF` 下的同名共享项，仓内 `Document` 为独立目录。仓根无 `.codegraph`。

| 样本 | 身份与证据边界 |
|---|---|
| 2026-10-10 一期 | `artifacts/dimension-drop-20261010-2315/deployment.json` 在共享主工作区仍可读。收据载 `0.2.3-dimension-drop.20261010.r1+fa7acdeeb59c9011ff833d0f01e6a2ca2229d20a`、激活日期及 PVF `ADAC21543D89AE1A8228C6D6031757BB54A5A15F996AF062B331B09795EBF096`。该代码是任务基线祖先。历史 PVF 在收尾记录所列路径已缺失，保留的 inventory 和 OBJ JSON 可作比较。收据的 Pending 是部署时状态，部署后用户接受范围以[收尾](../../DimensionDungeonCloseout-20261010.md)及 [#74](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/74) 为准。 |
| ClientStore `dev` | 挂载目标 `versions/content/0.3.3-dev.1`，实哈希 `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`。 |
| ClientStore `release` | 挂载目标 `versions/content/0.3.2`，实哈希 `E1F3A25C93502708D499283CF7A6B8840EDB39C354CEB09CCB9E1133F3C123F2`。两种挂载身份只代表磁盘内容。 |
| `DNFClient-A21-upstream` | 原生 `DNF.exe` 实哈希 `1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`，同目录 PVF 实哈希 `8FA275A3FC91B482D66A2DCD744ACF3D309BA95EADC23BBBB0C209E9C2DEDFD7`。静态解包镜像身份与地址见 [NOTI 0x0222](../../../protocol/game/server-to-client/NOTI-0x0222.md#2026-11-29-a21-标志及-dgn3524-选图路径)。 |

使用[历史盘点工具](../../outputs/dimension-mechanisms-20261010/README.md)重跑三个可读取的 PVF。各自得到 13 DGN、138 MAP、198 OBJ、145 怪物代码。排除归档路径与哈希字段后，各次 inventory 均与历史 JSON 一致，六份 OBJ section JSON 相同。所有入选 MAP 均无 `1111/1112/1113` 的直接声明引用。`PvfProbe` 的十二个普通及教学 DGN、`3524`、七个下表所引 ACT 输出在三份 PVF 上相同。`7100` 的 DGN 在 dev 与 release 一致，唯一观测差异是上游普通格将 `53070–53074` 配在 `(1,0)–(5,0)`，本服配置在 `(0,0)–(4,0)`，Boss 格均为 `(5,0)`。引用清单对比覆盖直接声明与已提取 section，递归依赖和实机可达性需另取证。

## 地图、候选机制与最小样本

地图池以当前 PVF 为准，实际进入项以 A21 原生 UI 及 `START_MAP` 的 MAP ID 为准。普通六图含 `[entry dungeon]`，六个教学 DGN 带 `[necessary party] 1`，是否可从目标角色的入口选择、何时走 `layered` 分支仍为 `Unknown`。下表中的动作脚本是 `ContentStatic`。客户端类的执行分支、主机归属和多人同步需按样本回答。`WireCaptured` 只用于具有动作时间点、端点及原帧的结果。`ClientVerified` 包括一期记录和本页单列的实机反馈。

| DGN / MAP | 当前依据与差额 | 最小实机样本及通过判据 |
|---|---|---|
| 普通哥布林王国 `62 / 16101` 与融合 `7100 / 53071` | `61982` 碉堡各有相同的 11 条 MAP 子怪行，`61337 ×4`、`61338 ×3`、`61339 ×4`。同房声明 `61340` 巨型发条克利克。其 `eat.act` 在 hit gauge `>=9` 时请求切换动作，`full.act` 含清理碉堡及三种召唤怪的引用和 `DIE_COMMAND`，`destroy.act` 含爆炸动画。`61985/selfkill.act` 有 120 秒清理分支。上述为 `ContentStatic`，进食计数、实际分支、模板网络序号和多人同步归属仍待逐段取证。 | 保留碉堡和召唤怪。A 把碉堡出来的哥布林引到机器前，B 观察，继续喂到爆炸。对齐双方看到的吞怪、机器爆炸、碉堡及剩余哥布林消失、清房和开门，并对照 actor 序号、`DIE_MONSTER`、掉落及切房。若先触发超时，作为独立分支记录。优先取普通双人样本，融合房到达后按同一动作补样。 |
| 虚无之境 `66 / 17054` | `10285` 管理器的 `[basic action]` 为空，`10286` 有实体碰撞。`block1.act` 含受击创建 `8574` 和检查 `56023`/`76039` 后销毁的分支，`warningblock.act`、`block2.act` 所读为动画组合。需要确认推箱位置、目标判定及怪物状态的所有者。 | 双人进房，A 操作一只箱子，B 记录起始位置、碰撞和成功时刻，至少完成一次达到目标的动作和后续开门。若存在自然回退或失败，录一例，重访时核对状态。通过条件是两端对碰撞、目标与可通过出口的结果一致，且日志说明状态来自本地、P2P 或 Game。 |
| 虚无之境 `66 / 17058` | `14133` 的 `_AutoTile_Boss.act` 只声明主体及 Boss 效果、气体等动画，MAP 另有 `14105–14109` 地板对象与怪物 `63020`。实际阶段及参与方式 `Unknown`。 | 接上一个双人 run 进入 Boss 房，先观察一次完整可见地板阶段，再击杀 Boss。两端记录同一时段的提示、站格结果、伤害或可操作性与通关；有条件时同一阶段一人按提示，一人故意错一次。效果动画允许本地差别。若同一客观判定造成一端能继续、一端被阻塞，才追读控制类及对端状态。 |
| 黑色大地 `67 / 15083` | `10362` 有一条 `56025` 子怪模板。`micha.act` 检查 `56024/61391` 数量并可销毁自身，MAP 同房可见声明 `61391`。PVF 的 `56025`、`61391` 均名为圣者米歇尔。普通路线从 `(5,0)` 的 MAP15079 往左走，米歇尔在第 5 间、Boss 前一间。对象、模板与最终击杀的网络序号待证。 | 双人各观察第一次倒下、复活切换到状态 2、继续战斗到最后击杀，核对两端的可攻击目标、清房与出口。若需进一步定位同步，保留阶段前后的 actor 序号或控制状态及掉落投影。 |
| 教学虚无 `180 / 39101`、`39139` | 两张 MAP 有 `10285` 与 `120007`，`39139` 另有 `121000`，二者均无普通房的 `10286` 直接声明。 | 用单人原生入口确认实际 MAP，录一次箱子教学触发、通过和出口。`39139` 只在原生路径实际进入时采，保留入口前置条件。普通双人箱子样本不覆盖教学。 |
| 教学哥布林 `183 / 39122`、`53077` | 两张 MAP 直接引用 `61985`，均未直接声明 `61982`。必须分辨原生路径实际进的是普通教学、`layered` 还是其他地图池成员。 | 单人实录入场、可见自爆动作及门控。若只到其中一张，把另一张标为未触发，并记录选项、难度与尝试入口。 |
| 普通 `63 / 16200–16205`、`64 / 16300–16305`、`65 / 15074–15078, 15085` | 分别为蠕动之城、兰蒂卢斯的鹰犬、巴卡尔之城。历史关注的上述对象未直接命中，当前盘点没有逐房控制类或可复现行为差额。 | 各入口一次自然走图，保留实际房间序列、每房首次加载、可见特殊动作、最后击杀与出口。没有动作差额的房间先保留为入口基线。若出现异常，复录该房并加双端对照。 |
| 教学 `181/182/184/185` | 分别对应巴卡尔、黑色大地、蠕动、鹰犬单人；存在普通与 `layered` 配置，重点对象未直接命中。 | 每个可见入口一次单人选图和首个阶段、切房记录。原生 UI 未显示时保留入口、角色条件和画面，状态记未触发。若出现与普通房不同的机制推进，独立定位对应 MAP 再补样本。 |

## 服务端职责与对照

- `CurrentImplementation`：[#74 的入场路径](../../DimensionDungeon-20261010.md)使用 CMD0010 按 PVF 标记进入异界领域服务，运行时复用普通 `DungeonRunStore` 的异界玩法类型和 Cell。`PvfDungeonRoomActorSource.GetAsync` 返回无条件声明的子怪，`DungeonRoomRuleService` 保留父对象的模板拥有者及序号，`DungeonCellFactory` 分配运行序号，`DungeonEntrySlice` 将子模板写入 `START_MAP` actor 记录。这说明服务端维护模板身份，画面是否开场即生成由客户端消费决定。
- `DungeonCellActorState.BlocksClear` 对特殊对象子怪还要求 `IsSceneOwnedWave`，当前识别范围为经路径核对的电梯 `1112` 与 GentDefence 波次。这些异界候选的子模板当前不单独阻塞清房。`DungeonRunStore.Combat.TryClaimActorDeath` 按活动 run、当前 Cell 和 actor 序号申领并检查重复。遇到未知序号、提前放行或多次掉落时，先区分模板实际消费、客户端生成、敌对/占位标志和奖励事务。单有子模板或 ACT 召唤指令，尚不足以认定重复生成或漏判。
- 定时或全队一致的房间机制若证实需要权威推进，由内容侧提供确认过的机制定义，Cell 维护阶段，领域服务处理加载屏障、死亡/清房及出口，期限由既有 `DungeonDeadlineScheduler` 管理，`EventService` 提交通知，Protocol 只投影客户端已证实的消息。现有投影复核 run/房间版本与在线会话。电梯 `00FE` 对 `1113` 有专用语义，专属机关应按自身证据绑定通知。参考[房间机制](../../dungeon-room-mechanisms-20261010.md)及[地下城玩法种类](../../DungeonRunKinds.md)。
- `UpstreamStatic` / 参照：ServerS4A21 `1870c85` 的 `DungeonCatalog.IsDimensionDungeon`、`DungeonEntryHandler` 和 `DungeonSettlementHandler` 支持入场分类与次数/奖励线索。该仓及 `Research/third-party-s4a21-v3.3/decompiled` 定向查 `DIMENSION_SPACE_INFO` 只有枚举引用，未定位发送点或上述几个机制的业务调用。`70Reference` 的 `Research/1995chen-dnf` 是容器与部署项目，定向搜索未找到可核对的地图协调实现。70 掉落参考已有[历史研究](../../outputs/tw70-chronicle-drop-research-20261010/findings.md)，适用范围为奖励对照。
- `ClientStatic`：`NOTI 0x0222` 至少读一个字节并写入客户端状态，其已定位的读取分支关联 DGN3524「异次元攻坚战」的选图操作。现有证据还未定位它在普通异界机关中的用途。留存的 ClientEvidence 跟踪目录、索引和仓内范围内未定位到可归档的 `NOTI 0x0222` 或覆盖本表机关动作的双端帧。相关结论及边界见 [NOTI 0x0222](../../../protocol/game/server-to-client/NOTI-0x0222.md)。

## 获得测试窗口后的操作顺序

2026-11-29 实机准备补记：两名测试角色在 CH100 圣者之鸣号从船尾进入选图，用户看到「融合的异次元裂缝」，并反馈实际进图由入口随机决定。服务端 `21:14:26` 记录 `town=17 area=2` 的互动选图，`21:14:31` 记录两人返回且 `runsEnded=0`。这段日志支持入口位置，尚缺选图提交和 `START_MAP` 来确认抽中结果。当前 PVF 同时声明融合 DGN7100（碉堡房 MAP53071）与 `etc/dimensiongate.etc` 的随机候选配置。记录入口名、入场实际 DGN 和房间 MAP，避免用同一入口名归并不同实机路径。

同一测试环境随后记录双人入场 `DGN65 / startMap15085` 与 `DGN62 / startMap16100`，分别于 `21:18` 和 `21:20:39`。用户在哥布林王国第二房确认可见机关是引诱碉堡哥布林供机器吞食并触发爆炸，采样据此执行。入场日志证明此次 DGN 与参与人数，吞食、爆炸及开门的双端结果以本轮实际操作反馈为准。

**ClientVerified（范围限本次用户实测）。** 2026-11-29 双人普通哥布林王国第二房（DGN62，PVF 对应 MAP16101），用户按引怪、机器吞食至爆炸的主流程测试后反馈「那这个符合预期」。服务端入场日志确认普通难度和两名参与者。逐阶段双端帧、超时分支、融合 MAP53071 和其他机关各自保留待采。

**ClientVerified（范围限本次用户实测）。** 2026-11-29 双人黑色大地米歇尔房（DGN67，PVF 对应 MAP15083）中，用户指出米歇尔首次死亡后复活并切到状态 2，按双端复活、最终击杀及出口步骤测试后反馈「符合预期」。服务端入场日志确认普通难度、两名参与者和起始 MAP15079。阶段与 actor 序号仍无逐项原帧，尚不能据此确定同步通道或推广到其他变体。

**虚无之境的其他入口待确认。** dev、release 和上游客户端 PVF 的 `etc/dimensiongate.etc` 中，`[dimensiondungeon list]` 均只列出组队 `62/63/64/65/67` 和教学 `181/182/183/185`，`[designated random dungeon]` 为 `65/67`。普通虚无 `66` 和单人虚无 `180` 的 DGN、MAP 资源仍在，两者均未进入此候选表。CH100 船尾入口两轮共十次成功入场，依次为 `65/62/64/67/63` 和 `64/62/65/64/62`，与该组队候选吻合。`7100` 的六房也没有 `17054/17058`。本轮用下述隔离入口采样。

日服运营公告确认 2016-11-22 将异界合并到「融合的异次元裂缝」，入场随机抽取哥布林王国、兰蒂卢斯的鹰犬、巴卡尔之城、黑色大地、蠕动之城之一。这五张图与上述三份 PVF 的组队候选一致。官方公布了合并方案，虚无之境未入选的具体原因仍未知。[Nexon 日服异界改版公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=7777)

**ClientVerified（限第二房双人正向流程）。** 2026-11-29 隔离 Host 和两个客户端使用专用 PVF `content:0.3.3-a21-145-dgn66.1`，将普通候选固定为 DGN66。服务端 `host-66.out.log` 在 22:01:34 确认双人普通 DGN66，起始 MAP17053。该 PVF 将第二房绑定为 MAP17054。用户实测完成推箱并通过第二房，随后明确确认双端表现无异常。箱子动作和开门的具体同步通道仍待逐帧取证，Boss 地板另行验收。

**CurrentImplementation。** [PVF 房间对象读取](../../../Server/src/Dfo.Server.Infrastructure/Content/PvfDungeonRoomDropSource.cs)当前只将满足对象代码和资源路径条件的电梯控制器绑定为服务端机关。MAP17054 的推箱状态没有对应的服务端规则。[房间切换](../../../Server/src/Dfo.Server.Application/World/DungeonRunStore.Entry.cs)校验房间版本、目标及通路等通用条件，[换房处理](../../../Server/src/Dfo.Server.Protocol/Game/OrdinaryLoadingCommandPhases.cs)提交后向副本参与者投影新房间。本次实测支持沿用这一协调边界。

1. 确认服务端提交、频道、配置覆盖、客户端原版和探针版本、客户端与服务端 PVF 哈希。按 ClientStore 正常流程为独立测试环境准备两个 A21 trace 客户端。准备满足入口条件的 A（队长）和 B（队员），记录难度、必要任务、入场道具和抗魔。测试库若需要真实进度，先按已批准的窗口取得一致 SQLite 副本。记录两端时钟与角色对应，同步记录可见行为。入口失败时保留错误码、UI 和实际 `CMD0010`，停止该样本的房间判定。
2. 双人从原生入口按实际分配的地图采样。先录选图及入场后第一个房间，再按本表遇到的候选机关检查。若实际进入 `7100 / 53071`，执行融合碉堡的动作序列，结果记作融合碉堡双人样本。普通 `62 / 16101`、`66 / 17054,17058` 和 `67 / 15083` 各按实际 MAP 记覆盖，原生入口未触发时保留待采。组队后先验证双方加载完成且 P2P 正常。每房从 `NOTI 001C/001D` 或切房开始记录，到 `CMD 0025`/`NOTI 001E`、阶段动作、`CMD 0027`、`NOTI 0025/0026`、可能的拾取 `CMD 002B`、下一次 `CMD 002D` 或回城。记录 actor 及拥有者、对象代码、坐标、房间版本、画面事件、出口和掉落资格。`0100_network_hook` 的 Game 帧与服务端轨迹配对，UDP 需要同窗口两端记录，可用已登记的 `0060_udp_trace` 能力或受控网络日志。缺一端或 UDP 未录时，Game 安静只表示该通道未观察到帧。基础对照见 [A21 清房与过图](../../../protocol/patterns/data/traces/a21-room-clear-20260826.md)。
3. 先正常完成主样本。选一个出现共享状态的房间复测，B 延后加载，之后观察 A/B 顺序；已清房且存在可返回路线时重访一次；自然离队或放弃一次，再开新局确认旧房间状态或延后通知不会串局。若能正常复现两端同时作用于同一对象或同时报告同一死亡，保留一次该分支，检查最终状态及奖励只按同一死亡提交一次。后续如确立某个服务端权威机制，该机制分别验收加载、阶段、死亡/清房、出口、重访、放弃、过期投影及必要的多人分支。
4. 单人核对 `7100`、普通 `63/64/65` 和教学 `180–185` 的实际分配或独立可见入口。未触发的样本登记入口、角色条件和观察结果，保留日常次数供正常样本使用。若需要固定某张图复现，另取原生入口或另定隔离复现环境，保留原生随机入口的样本。画面动作无共享结果、死亡/掉落/出口均一致的样本无需升级为服务端协调任务。双端产生阶段、碰撞、出口或奖励的可重复分歧时，用入场角色互换和网络基线复测；如果 P2P 本身失败，先将该样本记为网络条件不足。
5. `0x0222` 独立采样。若环境明确提供 DGN3524 活动入口，用正常交互采一次入口不可用、一次可用的对照，从点击前开始保留原始 S2C `cmd=0, type=0x0222`、完整 body、客户端 UI 和 C2S `cmd=1, type=0x000F`。窗口没有该活动时保留 `Unknown`。`CMD 0x0222` 计分请求与 `NOTI 0x0222` 要按命令族区分。

采样结论按三类落档。双方机制状态与业务结果一致且可跟到本地或同伴同步时，记录客户端负责的范围。仅出现静态候选、显示差异、缺帧或不可达时，标明证据不足及最小补样。若证实权威状态分歧，记录精确 DGN/MAP、事件、帧角色和重复场景，再决定是否恢复 #145 实现及对应验收。报告只引用与结论相关的最小脱敏帧。

## 本轮验证结果

```yaml
kind: rks-verification
decision: pass
```

通过范围为 [TaskContract](TaskContract.md) 的准备交付。配置与一期记录的比较见本页首节，实机执行条件见采样步骤，协议静态复核见 `NOTI 0x0222` 人工区。

- `.NET 10.0.302` Release 构建 `Dfo.Pvf`、历史盘点工具与 `PvfProbe`，均为 0 警告、0 错误。PVF 对比可按[历史工具命令](../../outputs/dimension-mechanisms-20261010/README.md)和 `PvfProbe lst dungeon/dungeon.lst <id> 10000`、`PvfProbe dump <act> 1000` 重跑。比较 inventory 时仅排除 `Archive` 和 `ArchiveSHA256`，OBJ JSON 逐文件比较。原始盘点输出留在工作树忽略目录 `artifacts/a21-issue-145/`。
- 使用实际 dev PVF 跑既有 Release 定向测试。Infrastructure 的 `PvfDungeonActorDeclarationRegressionTests|PvfDungeonRoomActorSourceTests` 通过 7 项，Application 的 `DimensionDungeonTests|DungeonRoomMechanismTests` 通过 21 项，Protocol 的 `RoomMechanismProjection|UsageQuotaProjectionTests` 通过 44 项，总计 72 项，0 失败、0 跳过。它们覆盖现行声明、一期入场/次数和已有电梯及投影路径。
- 文档检查覆盖新增本地链接、NOTI 页自动生成区保持、Git 暂存文件范围及空白规范。
- 本轮未启动 Host 或客户端，未取得新实帧，未改代码或 PVF。实机、多人差额及活动开放条件继续待测。以上验证用于准备交付。
