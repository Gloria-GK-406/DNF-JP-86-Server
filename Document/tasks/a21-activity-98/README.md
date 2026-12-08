# A21 竞速、追逐与海战取证

范围为 [#98](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/98)，即 [#547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 35 项。**暂不实现，保留取证。** 列车追击的专项范围由 [#527](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/527) 跟踪。

## 旧三人竞速

2013-04-03 至 04-24 日服历史期次有完整玩家说明。赛丽亚房间邮箱旁的旗帜打开竞速菜单。角色至少 10 级，每日最多 10 次，入场金币随次数变化。组队、正在使用拍卖行、个人商店或便携强化机时不可进。每频道独立匹配，凑齐三人后开赛，期间禁止回城。玩家各自过障碍并可利用赛道道具，首位抵达后开启五秒结束窗口，及时抵达者依次排名，超时退赛者无奖。历史奖品是竞速兑换材料，可回旗帜商店兑换。官告没有说明断线恢复、同刻抵达、精确收费时点、费用退还或重复领奖规则。[Nexon 日服发布稿](https://www.4gamer.net/games/030/G003013/20130403024/)

| 环节 | 当前 A21 证据与适用边界 |
| --- | --- |
| 入口与准入 | **ContentStatic / Confirmed**。dev 与 upstream-ref 保留 `event/racingdungeon/racingdungeon.info`、竞速窗口和小地图资源。配置为三人开赛、等级 10–80，`[require fatigue]` 值为 `1`。入场表组合金币数和 `2682825 × 1`，物品为国服活动邀请函。`npc/chn_racing_flag.npc` 声明竞速角色与商店 57，两档的正式商店索引都将 57 登记为大富翁商店。两档的 `npc/npc.lst` 都未登记该旗帜或旧 `DNFRider` NPC，`itemshop/itemshop.lst` 都未登记 `dnfrider.shp`。A21 日服正常入口、期次、实际扣除和匹配条件仍待证。 |
| 加入、取消与入场 | **ClientStatic**。[CMD `0x0212`](../../../protocol/game/client-to-server/0x0212.md)、[`0x0213`](../../../protocol/game/client-to-server/0x0213.md) 有应答分支，原生上行仍未定位。入场 NOTI `0x01D6` 的回调为空，[`0x01D7`](../../../protocol/game/server-to-client/NOTI-0x01D7.md) 仅显示提示。现无证据把这些入口与房间建立、开赛加载或取消退款串接。 |
| 赛道、碰撞与进度 | **ContentStatic / Confirmed**。两档都有 `dungeon/event/race/dnfrider.dgn`，声明独立移图、带敌开门、移动属性限制、倒计时及退出限制。主 `dungeon/dungeon.lst` 未登记该文件，dev 的 1051 个可读登记 DGN 中没有 `[racing dungeon]`，赛道引用的地图在 dev `map/map.lst` 中未查到。`monster/monster.lst` 仍有竞速终点对象 65016，其 ACT 遇到附近玩家时执行自销毁。道具、路障和赛道资源可证明曾有专用交互。现无当期赛道资源与注册绑定，也无玩家碰撞、各席进度和终点提交的原生链。 |
| 排名与结算 | **ClientStatic / Confirmed**。[CMD `0x0214`](../../../protocol/game/client-to-server/0x0214.md) 只有同号空回调证据，未定位上行。[NOTI `0x01D8`](../../../protocol/game/server-to-client/NOTI-0x01D8.md) 读取到达记录后返回，[`0x01D9`](../../../protocol/game/server-to-client/NOTI-0x01D9.md) 读取结果记录后执行独立尾部调用，[`0x01DA`](../../../protocol/game/server-to-client/NOTI-0x01DA.md) 读取一个字节后返回。字段、界面效果、发奖线序仍待证。**ContentStatic**。两档奖品 `2749803` 是国服旧兑换材料，配置按三个名次和退赛给 `3/2/1/0`。历史日服资料未公布这组数量或物品 ID。 |
| 回城与重登 | **ClientStatic / Confirmed**。[CMD `0x0215`](../../../protocol/game/client-to-server/0x0215.md) 的状态门后为零字节上行。同号回调处理提示和窗口关闭。**Unknown**。缺少成功回城的后续帧、匹配中和赛中掉线处理、重登次数及资产快照。 |

内容档案为 dev `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2` 与 upstream-ref `8FA275A3FC91B482D66A2DCD744ACF3D309BA95EADC23BBBB0C209E9C2DEDFD7`。A21 静态复核用 20260922 RVA dump，镜像基址 `0x00400000`，SHA-256 `AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D`。在镜像中按 `push imm32` 与邻近 `MakeHeader` 直调查 `0x0212–0x0215`，只有 `0x0215` 命中。此方法不能排除间接或受运行时条件控制的构包路径。协议样本目录、`protocol/patterns/data/traces` 和共享 `ClientEvidence/traces` 未定位可归因到本活动的双向帧或实机记录。**WireCaptured / ClientVerified** 待补。

## 两个参照服务端

- **70Reference**。只读检查 `Research/1995chen-dnf/other/等级补丁/70/df_game_r`，SHA-256 `CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7`。`.rodata` 里有九个 `RACING_DUNGEON` 相关包名。ELF `.symtab` 有 `RacingDungeon.cpp` 编译单元及 `_GLOBAL__I_RacingDungeon.cpp`，该名称的符号搜索没有定位可对应加入、开赛、碰撞、排名或发奖的业务函数，`SeaChase`／独立海战也未命中。另用 `read_legacy_pvf.py` 检查台服 `Script.20130704.pvf`，SHA-256 `7D136C6AB1D2EF67A02662C5265B9453A9EFA7EC2227F20BAF5BC93E21CC2FCF`。台服登记 `DGN3055 → Event/Race/DNFRider.dgn`、`67 → DNFRider.shp`，配置三人、10–85 级、疲劳 4、奖品 `10000374` 数量 `5/3/2/1`，带推荐频道列表。可用于定位旧路线与商店，收费和名次发奖含义不能平移到 A21。两份 70 材料是各自的参照输入，尚无同一运行环境证据。
- **ServerS4A21 / UpstreamReference**。本地 `5ea893b6056426d3e0167963d229a2a7efb7376c` 中检索竞速枚举及 `Network/Handlers`、`Network/Parsers`、`Game/`、`GameWorld/` 的实现。竞速同名命中集中于 `PacketTypesA21.cs`、`RacingDungeonSnapshot` 和 DailyChallenge 的序列化、持久化、测试。`DailyChallengeBodyBuilder` 使用这些组生成 [NOTI `0x0286`](../../../protocol/game/server-to-client/NOTI-0x0286.md) 的挑战项与剩余进度，未找到三人赛队列、赛中或发奖处理。上游把 `RACING_DUNGEON_ENTER_COUNT` 列为下行 `0x039F`，A21 当前 NOTI 普查未见该号注册，A21 [同号 CMD](../../../protocol/game/client-to-server/0x039F.md) 用于装备附加效果。旧名 `0x0335` 的 A21 实际消费者是[领主塔奖励](../../../protocol/game/server-to-client/NOTI-0x0335.md)。海上追击有明确的 `DungeonCommandParser`、`SpecialDungeonMechanismApplicationService` 和 `SpecialDungeonNotifier` 路径，零／非零分结果并投影 Buff，金币物件报文只观察。其 A21 正文及分房差异由 [#527 证据](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/527) 跟踪。

## 其他候选与主线覆盖

| 候选 | 已核实的边界 |
| --- | --- |
| DGN2006／8002 特快列车追击战 | 两档均登记专用 DGN。`specialdungeonmodule.etc` 的 `[sea chase]` 声明成功 Buff 51、52、53，失败组为空。原生 [CMD `0x026D`](../../../protocol/game/client-to-server/0x026D.md) 和[金币物件 `0x0270`](../../../protocol/game/client-to-server/0x0270.md) 都归于这一开场小游戏。`main` 有通用地图、房间与清图路径。专用成败、分房、增益及退出由 [#527](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/527) 单独跟踪。 |
| 海上列车普通／任务地图 | 两档登记 DGN86、87 和任务地图 502，dev 的 `worldmap/lufthafen.wdm` 同区也有 DGN2006／8002。NPC 33、船和海炮资源，以及共享区域均只证明场景存在。未见 86／87／502 复用上述追车报文或单独海战房间、队伍、胜负及结算协议。海战的独立可玩变体仍为 **Unknown**。 |
| 已单列的跑酷、下潜和战舰 | DGN6001 `YundyRun` 对应 [#504](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/504)。DGN6005 的冒险家养成水下资源核对 [#502](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/502) 与 [#510](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/510) 的入口和各自报文。DGN4108–4111 超级战舰另见 [#545](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/545) 及其[阶段领取](../../../protocol/game/client-to-server/0x04D3.md)。舰炮防御与恢复计时属于现有安图恩阶段，见 `AntonRaidPhaseRuntime`。这些场景没有提供三人竞速的可替换入口。 |
| 通关时间和排行 | 主线 [PR #221](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/221)、[PR #487](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/487) 涵盖巨龙准入、计时结晶和 Buff。[巨龙记录](../giant-dragon/Verification.md) 区分普通图实测与恢复的 DGN3539 等配置。原生[`0x0407`](../../../protocol/game/client-to-server/0x0407.md) 查询的榜单入口仍待绑定。泰拉碎片的 [`0x0268`](../../../protocol/game/client-to-server/0x0268.md) 和 [`0x0225`](../../../protocol/game/server-to-client/NOTI-0x0225.md) 独立归 [#546](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/546)。 |

**CurrentImplementation**。主线有通用的副本、房间、离场和托管活动能力。常规组队共享房间，旧竞速则要求记录每位玩家各自移图和过线。主线未接入三人竞速的匹配、独立进度和结算。

## 后续取证路径

1. 用户安排实机窗口后，用 ClientStore 的 A21 `trace` 档和隔离环境，先从赛丽亚房间邮箱旁找旗帜，尝试竞速和商店的各自菜单，并录入口启用前后的登录投影。记录客户端、PVF、活动期次和频道。现行档无入口时，下一项可验证输入是可运行的同版活动配置及赛道目录，或可注明版本的旧日服启动与成套留帧。单有窗口资源不足以验证开赛。
2. 入口可达后，用三个可参赛角色同频道排队，先让一个取消，随后凑满开赛。另测异频道、等级不足、已组队、资金／资格不足。三端保存加入、撤销、加入计数、入场通知和加载的双向顺序，记录扣费与次数是在排队、开赛还是结束落账。重点采 CMD `0x0212–0x0215`、NOTI `0x01D6–0x01DA` 与相邻房间、加载、资产更新帧。
3. 分别记录独立过门、碰撞或拾取、首位过线、其他人窗口内过线和超时。两局使用不同队员顺序，核对每席身份、名次、计时、结果界面和实际入包。再测排队／加载／赛中断线、重复过线、回城重登、满包和跨日。若发现独立海战入口，先用其原生开场与一次胜负样本绑定 DGN、控制者、进度、退出和奖励，再核对与 #527 的覆盖关系。
## 取证复核

- `PvfProbe` 构建成功。dev 和 upstream-ref 各通过 7 项只读断言，覆盖竞速配置、独立移图、DGN／MAP 索引、NPC、商店和列车 DGN。用 legacy PVF reader 验证台服的 3055 与 67 映射，Capstone 定点复核 A21 发送及接收指令。
