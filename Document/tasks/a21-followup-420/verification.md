# #420 NPC 外观染色复核结果

实机已确认 A21 赛丽亚原生染色入口与首次染色成功，并捕获四部位请求。基于 `ccb5ed271` 接入赛丽亚免费染色，同号回执和重登快照已用隔离 TCP Host 验证。客户端重登后的显示待实机复测。主线晶体赠礼和重登好感展示已由 `e1afc1860`（#423）交付。 [Issue #420 正文](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/420) · [原赠礼实机验收](../a21-issue-420/user-test.md)

## A21 和现行内容

`ClientStatic` 使用 `ClientEvidence/dumps/dnf-dump-20260822-184128-028-16280/DNF-memory-rva.bin`，基址 `0x00400000`，SHA-256 `9377c89c378751dd49d8b34de71281b0885e3bea6b2b00ba7859e30d9c2c0584`。ClientStore dev 原生 `DNF.exe` 的 SHA-256 为 `1f8244d3f7309bbe2fde4299e1863a894f6b28d5707bf01732980585b20b00dd`。构包、接收、门控及刷新地址见 [CMD 0x032A](../../../protocol/game/client-to-server/0x032A.md#a21-npc-外观染色) 和 [NOTI 0x02E7](../../../protocol/game/server-to-client/NOTI-0x02E7.md#a21-静态复核s2c-noti-0x02e7)。

`ContentStatic` 使用 `PvfProbe` 读取 ClientStore 三份档案。三份的 `etc/npcfavorsystem.etc` 解码内容相同，`[favor condition level]` 为 20，`[npc color map]` 含 48 个色号，`ui/npcfavorsystem/npccolor.xui` 均在文件表内。晶体数量与每日次数使用独立的赠礼配置。以 NPC 表、场景动画及 NPK 索引核对实机候选。

| 内容 | `Script.pvf` SHA-256 |
|---|---|
| `content:0.3.3-dev.1`（dev） | `a97132dda0970b3e0ce7c3de8052acf0be2664f52e26c819b1d8cb6d427cfcd2` |
| `content:0.3.2`（release） | `e1f3a25c93502708d499283cf7a6b8840edb39c354ceb09ccb9e1133f3c123f2` |
| `content:upstream-ref`（参照） | `8fa275a3fc91b482d66a2dcd744acf3d309ba95eadc23bbbb0c209e9c2defd7` |

| dev 候选 NPC | `npc/npc.lst` 对应脚本 | `[favor level point]` | 默认场景贴图基名与四个遮罩 |
|---|---|---|---|
| 1 林纳斯 | `Linus.npc` | `10000 / 30000 / 40000` | `Linus`，有 `mask01..04` |
| 2 赛丽亚 | `Seria.npc` | `10000 / 30000 / 40000` | `Npc_se`，有 `mask01..04` |
| 64 米内特 | `Minet.npc` | `10000 / 30000 / 40000` | `Npc_Minet`，有 `mask01..04` |
| 78 米娅 | `Ria.npc` | `50000 / 100000 / 110000` | `Npc_Ria`，有 `mask01..04` |

三份内容的 `ImagePacks2/sprite_map_npc.NPK` SHA-256 都是 `2a6e24ea69d1818d9f1851cad9fb033aedbdb4d61b38c797aa940d42cc37e998`。索引同时保留 `lunar_2015_linus.img`、`xmas_2013_linus.img`、`xmas_2012_npc_minet.img` 等旧活动贴图。客户端按当前动画找遮罩，实机取证应选择默认造型并记录使用的场景。表中的 NPC 有静态资源支持，实际菜单可达性仍需逐个验证。

## 参考边界与接入条件

- `CurrentImplementation`。`NpcFavorOperationSlice` 接收赠礼及染色。染色在现有事务内只更新 `character_npc_dye`，提交后回发起角色。`SelectedCharacterStateMessageFactory` 在 PvE town-ready 后发送同一角色的好感和已保存颜色。第一版在当前地图有赛丽亚且等级、第二档好感与色号符合 PVF 时受理。当前 dev PVF 对应 20 级、30000 好感和 48 个色号。
- `70Reference`。`Research/1995chen-dnf` 的 `504b4a37` 中，`other/等级补丁/70/df_game_r` 可定位 `CUser::processNPCGiftOnLevelUp` 与 `CNPCDynamicInfoManager::makeNotiPacketNPCMood`。台服 70 的 `Script.20130704.pvf` 中 `npc/seria.npc` 有旧赠礼和心情倍率，文件表未发现 `npcfavor` 文件。该代机制仅用于识别旧协议与内容遗留。
- `UpstreamReference`。ServerS4A21 `5ea893b6` 的 `NpcFavorOperationRequestCodec` 和 `NpcFavorHandler` 只接受赠礼，成功回同号响应和库存更新。`NPC_FAVOR_POINT_INFO` 可见于 opcode 枚举。该版本无可比的染色成功、非空快照或重登线序。
- 韩服 2016 年公告给出阶段解锁及免费四部位染色，后来的日服公告说明 2026 年恢复好感系统。两者提供地区对照。本服按用户决定采用免费规则。参考服若能取得同版成功帧，可继续确认原始消耗、门控来源和推送时序。 [韩服原公告](https://df.nexon.com/pr/actupdate/MDAwODQ/?cat=101) · [日服开发者公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=25963)

## 静态复核阶段的验证

- `dotnet build Server/86JP.Server.slnx` 成功，0 警告、0 错误。`Tool/PvfProbe` 构建通过。自动核对三份档案的好感配置内容相同、48 个色号连续，四个候选的 16 张默认造型遮罩齐全。
- 使用匹配 dev PVF 的定向测试通过 13 项。Application 5 项涵盖晶体赠礼、日切、拒绝、事务回滚和重选。Infrastructure 2 项验证现行 PVF 晶体规则与城镇 NPC。Protocol 6 项包含 town-ready 后的 `0x02E7` 正文、空表行为和职业切换重同步。
- 扩展到整组选角转录时，基线的 `AcceptedEntryTranscript_StaticBytesExceptReferenceOnlyTitleExtensionMatchAcceptedBaseline` 在第 13 帧 `USERINFO 1` 的 SHA-256 断言失败。移除 `PVF_ARCHIVE_PATH` 后单跑复现相同摘要差异。该断言使用无好感条目的选角资料，差异帧为 `0x0002`。
- 任务文档与协议正文中的 19 个本地链接、任务文档里的协议锚点，以及协议对账脚本自测均通过。项目引用检查覆盖 13 个生产项目和 32 条直接引用，通过。
- 全仓协议对账脚本在改动前后均报告 786 项失败，首项为当前 `ClientMessageType` 引用无法解析。该脚本的结果未作为本轮通过依据。

## 实机观察

2026-12-01 在 dev PVF 的天帷巨兽旅馆，用户用 `DyeHigh` 对赛丽亚打开染色窗并提交四部位。`DyeLow` 未见染色项。两名角色均为 40 级，赛丽亚好感分别为 40000 和 12000。开窗证明该会话的入口门槛已通过，具体临界点、`0xB9` 来源和值仍待单独取证。

客户端未加载收发包采集插件。15:13:02（北京时间）通过 Npcap 本地回环在独立 Game 连接上捕获一条客户端 `CMD 0x032A`，与用户报告的四部位提交对应。复核请求长度、NPC ID 和四组部位值通过。抓包只记录该方向和类型。 [原始 body](../../../protocol/game/client-to-server/samples/032A-20261201-01.hex)

取请求样本时，宿主只受理操作 `0`。该次观察用于确认菜单和发送路径。金币和晶体的成功路径另见下节打线测试。

## 接入验证

- 注册路径回归测试先在接入前收到空回执集合，接入后通过。定向测试共 109 项，覆盖原生请求回执、低等级／低好感／错误颜色／重复部位／陈旧请求拒绝、角色隔离、赠礼回归、选角快照与结构迁移。
- 服务端 Unit 共 2291 项通过，完整迁移项目 81 项通过，项目引用检查通过。Host 的源码架构测试需要从 `Server` 下定位解决方案，已在 `Server/TestResults` 中独立复跑该项目的全部 17 个 Unit 用例。
- 隔离 TCP Host 使用取证库的一致副本，迁移从 v55 到 v57，保留原有好感、日账、金币与晶体。送入原生四部位样本，收到 `01 01 02 00 00 00 04 00 05 01 16 02 19 03 03`。随后把部位 2 更新为 `0`。重复旧帧、低好感角色提交均无成功回执。新连接选回 `DyeHigh` 收到的赛丽亚颜色是 `(0,5) (1,22) (2,0) (3,3)`，`DyeLow` 无颜色。整轮后金币、晶体、好感与赠礼账本与起始值一致。清空自动测试写入的颜色后保留独立服务用于实机。

## 待实机复测

2026-12-01 用户在实现构建 `f14ab4072` 的隔离服确认赛丽亚染色成功。对照迁移前备份和当前库，`DyeHigh` 的赛丽亚四个部位分别保存色号 `3、29、40、17`，`DyeLow` 没有染色记录。`DyeHigh` 的金币为 100000、账号无色小晶块为 700，赛丽亚好感和赠礼账本与测试前相同。该次确认覆盖首次成功及落库，实机重登尚无记录。

1. 正常退出并重新登录 `DyeHigh`，进房后观察赛丽亚外观，重开染色窗核对已存色。
2. 重开窗口后单改一个部位，观察其余部位。想核对角色隔离时，切到 `DyeLow` 看外观，再切回 `DyeHigh`。

其他 NPC、节日造型、精确门控来源及参考服线序继续单独取证。

旧 `CMD 0x00DE`、`NOTI 0x00C2`、`NOTI 0x00C3` 仍需要各自的实际入口与双向证据。现有好感验收和接口继续以 [#423](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/423) 为依据。
