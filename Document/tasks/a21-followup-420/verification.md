# #420 NPC 外观染色复核结果

本轮实机确认 A21 赛丽亚原生染色入口，并捕获四部位请求。成功回执、快照颜色对和渲染路径有静态证据，服务端受理、资产变化与重登尚待线证。主线的晶体赠礼和重登好感展示已由 `e1afc1860`（#423）交付，静态染色记录由 `406e235cb` 经 #450 合入。本轮分支基于 `d51f0f5b3`。 [Issue #420 正文](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/420) · [合并与验收评论](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/420#issuecomment-7250927866) · [本服实机验收](../a21-issue-420/user-test.md)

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

- `CurrentImplementation`。`NpcFavorGiftSlice` 仅注册晶体赠礼。`NpcFavorDomainService` 和 `character_npc_favor` 保存角色的主 NPC 好感与次数。`SelectedCharacterStateMessageFactory` 在 PvE town-ready 后向选中角色发 `NpcFavorPointInfo`，当前编码器固定输出零个颜色对。既有测试和实机覆盖赠礼、名称变色、台词和赠礼计数。
- `70Reference`。`Research/1995chen-dnf` 的 `504b4a37` 中，`other/等级补丁/70/df_game_r` 可定位 `CUser::processNPCGiftOnLevelUp` 与 `CNPCDynamicInfoManager::makeNotiPacketNPCMood`。台服 70 的 `Script.20130704.pvf` 中 `npc/seria.npc` 有旧赠礼和心情倍率，文件表未发现 `npcfavor` 文件。该代机制仅用于识别旧协议与内容遗留。
- `UpstreamReference`。ServerS4A21 `5ea893b6` 的 `NpcFavorOperationRequestCodec` 和 `NpcFavorHandler` 只接受赠礼，成功回同号响应和库存更新。`NPC_FAVOR_POINT_INFO` 可见于 opcode 枚举。该版本无可比的染色成功、非空快照或重登线序。
- 韩服 2016 年公告给出阶段解锁及免费四部位染色，后来的日服公告说明 2026 年恢复好感系统。两者提供地区对照。当前 A21 仍需验证 `0xB9` 在会话中的门控、实际入口、是否消耗资产，以及确认后的推送与重登恢复。现有 PVF 的赠礼数量和旧活动素材分别属于各自的内容。 [韩服原公告](https://df.nexon.com/pr/actupdate/MDAwODQ/?cat=101) · [日服开发者公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=25963)

## 自动验证

- `dotnet build Server/86JP.Server.slnx` 成功，0 警告、0 错误。`Tool/PvfProbe` 构建通过。自动核对三份档案的好感配置内容相同、48 个色号连续，四个候选的 16 张默认造型遮罩齐全。
- 使用匹配 dev PVF 的定向测试通过 13 项。Application 5 项涵盖晶体赠礼、日切、拒绝、事务回滚和重选。Infrastructure 2 项验证现行 PVF 晶体规则与城镇 NPC。Protocol 6 项包含 town-ready 后的 `0x02E7` 正文、空表行为和职业切换重同步。
- 扩展到整组选角转录时，基线的 `AcceptedEntryTranscript_StaticBytesExceptReferenceOnlyTitleExtensionMatchAcceptedBaseline` 在第 13 帧 `USERINFO 1` 的 SHA-256 断言失败。移除 `PVF_ARCHIVE_PATH` 后单跑复现相同摘要差异。该断言使用无好感条目的选角资料，差异帧为 `0x0002`。
- 任务文档与协议正文中的 19 个本地链接、任务文档里的协议锚点，以及协议对账脚本自测均通过。项目引用检查覆盖 13 个生产项目和 32 条直接引用，通过。
- 全仓协议对账脚本在改动前后均报告 786 项失败，首项为当前 `ClientMessageType` 引用无法解析。该脚本的结果未作为本轮通过依据。

## 实机观察

2026-12-01 在 dev PVF 的天帷巨兽旅馆，用户用 `DyeHigh` 对赛丽亚打开染色窗并提交四部位。`DyeLow` 未见染色项。两名角色均为 40 级，赛丽亚好感分别为 40000 和 12000。开窗证明该会话的入口门槛已通过，具体临界点、`0xB9` 来源和值仍待单独取证。

客户端未加载收发包采集插件。15:13:02（北京时间）通过 Npcap 本地回环在独立 Game 连接上捕获一条客户端 `CMD 0x032A`，与用户报告的四部位提交对应。复核请求长度、NPC ID 和四组部位值通过。抓包只记录该方向和类型。 [原始 body](../../../protocol/game/client-to-server/samples/032A-20261201-01.hex)

本轮宿主只受理操作 `0`。实机请求后只读核对隔离库，赛丽亚好感仍为 40000／12000，两名角色各有 100000 金币、账号有 700 无色小晶块，与测试前一致。该差分适用于未受理的请求，成功消耗、外观刷新和持久化仍待验证。

## 待实机取证

1. 等用户安排测试，准备匹配内容的 A21 trace 客户端与独立测试会话。准备两名同账号角色，等级满足 20 级。为一名角色在隔离环境准备候选 NPC 的阶段 2 或更高好感，保留另一名角色的低好感作对照。优先从默认造型的林纳斯或已见赠礼样本的米娅开始。记录客户端、PVF 哈希、地图、NPC ID、角色等级、精确好感点与角色性别。
2. 高低好感角色分别打开同一 NPC 菜单，记录染色菜单、确认后窗口或拒绝文本，以及首次到场、首次对话和重开菜单时的双向帧。入口不可用时保留窗口失败证据，后续定位 `0xB9` 查询值、当前动画路径和阶段判定。继续取成功帧需要能实际完成染色的匹配会话。
3. 记录金币、背包、晶体、好感和当日次数。先保存一个部位，再一次保存两个部位，随后恢复原色。每步记录 `CMD 0x032A` 请求与回执、窗口状态、NPC 各部位、资产前后值及同时到达的库存／金币或 `NOTI 0x02E7`。另记未改色确认和失败场景，辨认消耗与拒绝码。
4. 用同地图旁观角色核对是否看到染色。发起角色切换地图再返回，随后回选同账号角色、切回发起角色并退出重登。比对首次渲染、颜色快照时机、NPC ID、颜色对、好感与次数。若选到共享主 NPC 的候选，记录共享表中的角色与 NPC 键并分别观察贴图。补齐原始帧后再确定持久化和投影路径。

旧 `CMD 0x00DE`、`NOTI 0x00C2`、`NOTI 0x00C3` 仍需要各自的实际入口与双向证据。现有好感验收和接口继续以 [#423](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/423) 为依据。
