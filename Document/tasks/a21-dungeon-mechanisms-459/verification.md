# #459 A21 地下城专属机制

本轮交付 DGN88 房间首次加载时的 AT-5T 投影。其余机制有独立的取证入口和待核规则。[任务契约](TaskContract.md)

## 证据来源

- `ClientStatic` 使用登记的 [A21 镜像](../../../protocol/evidence.md)，基址 `0x00400000`，SHA-256 `AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D`。取房间对象组、响应读序、任务窗口和结算分支的有界指令。
- `ContentStatic` 直接读取 ClientStore dev `a97132dda0970b3e0ce7c3de8052acf0be2664f52e26c819b1d8cb6d427cfcd2`。release `e1f3a25c93502708d499283cf7a6b8840edb39c354ceb09ccb9e1133f3c123f2` 与 upstream-ref `8fa275a3fc91b482d66a2dcd744acff3d309ba95eadc23bbbb0c209e9c2defdfd7` 也分别包含 DGN88 载具和 DGN153 炼金炉规则。以 dev 的分房和任务配置为本分支对照。
- `S4A21Reference` 现场参照 checkout 为 `5ea893b6056426d3e0167963d229a2a7efb7376c`。载具用 `DungeonRandomizedObjectSelectionService`、`DungeonNotificationBuilder.BuildStartMap`、`A21TutorialProtocolSelfTest` 对读。四塔和列车用 `SpecialDungeonNotifier`、`SpecialDungeonNotificationSender`。快捷结案用 `QuestScenarioModeClearApplicationService`。台服 70 资料用于对照通用选迷宫和猎杀条件，未找到足以裁定本批日服线序的同机制样本。
- 本轮新增 DGN88 单人候选服实机和服务端接收的 `0x013C` 正文。其余机制维持现有静态证据与待实机边界。
- dev PVF 另保留 `Event/BlueMarble/3033.dgn` 的同名活动图，声明 `[bluemarble]` 和多条 `61235`。本轮的载具计划只读取 DGN88。NOTI 族的 [0x026B 转职体验](../../../protocol/game/server-to-client/NOTI-0x026B.md)、[0x026D 活动结束](../../../protocol/game/server-to-client/NOTI-0x026D.md) 和 [0x0315 冒险家养成](../../../protocol/game/server-to-client/NOTI-0x0315.md) 各有独立身份，适用活动及地区另行取证。

## 地图与未闭合事项

| 项目 | 可复测入口和已知结果 | 本地交付或待确认 |
|---|---|---|
| DGN88 AT-5T | 普通路线 `22435`。任务 `2159` 在 `57350` 找到车，进 `57351` 按任务提示清障。任务 `2160` 在 `57358` 找车。 [初生](../../../protocol/game/server-to-client/NOTI-0x001D.md#根特北门-at-5t-初生459) | 现有编码器使用所选普通或剧情迷宫的初生记录。候选仅发首次入房对象组，`[regenerate] 99`、小地图标记和再次生成的线序待取证。挂载、离车和销毁观察两端车主、位姿及关联帧，控制协议尚未接线。 [0x013C](../../../protocol/game/client-to-server/0x013C.md) · [0x0128](../../../protocol/game/server-to-client/NOTI-0x0128.md) |
| DGN153 炼金炉 | 普通起始 MAP `8100/8104` 各一炉。任务 `1892` 路线有六个单炉房，终点 `59452` 的 `65026` 命中配置怪物。原生回包读取累计数并显示金币和指定物品增益提示。 [0x0265](../../../protocol/game/client-to-server/0x0265.md) | 确认模板请求、累计提示和目标，计数与发奖仍待实帧。需核 `0x0027` 与 `0x0265` 的关系、定位当前房的方法、重复和换队长处理、普通 Boss `66417` 是否适用，以及金币与独立掉落如何使用 PVF 参数。 |
| DGN2005／8001 四塔 | 普通入口 `17059`，任务 `12691–12694`。循环入口 `36284`，任务 `15269`。限时 300 秒，两种塔 `69201/69210` 各两座。 [0x026B](../../../protocol/game/client-to-server/0x026B.md) | 计时上报是配置整秒。A21 成功回调还消费两个字节，S4A21 的单字节成功体缺这两项。分别实测限时内与超时，核门、空投过场和普通／隐藏 Boss 房。DGN2005 的 `17068/17069` 与 DGN8001 的 `36293/36294` 分别归各自 Run。 |
| DGN2006／8002 列车 | 任务 `12687` 或普通地下城从 `17073` 开始，循环版从 `36298` 开始。PVF 配失败去 `(1,0)` 的 `17074/36299`，成功去 `(6,0)` 的 `17079/36304`，成功增益表 `51/52/53`。 [0x026D](../../../protocol/game/client-to-server/0x026D.md) | 普通与循环各留独立分流。先核参与者筛选、结果帧受众、回执尾字节、后续换房和增益生效及清除。通用续关由 #119 跟踪。 |
| 场景快捷结案 | 已定位窗口 `0x345`、确认文案和 `u32` 构包，日文文案描述区内结案且不给任务经验与奖励。 [0x0315](../../../protocol/game/client-to-server/0x0315.md) | 从角色超过旧剧情等级后的原生入口采样，核任务组、等级判定、物品变化和任务清单刷新。普通结案与任务券仍走各自入口。 |
| 简单／困难引导 | 地区 `22`，DGN156 蘑菇庄园、任务 `1814–1816`。原生引导能入队 NPC 对话，选择写本机配置。 [0x02DE](../../../protocol/game/server-to-client/NOTI-0x02DE.md) | 两个新角色分别选简单和困难，核登录／选图的发帧条件、设置改档和下一张剧情图的进图实际难度。 |
| 冠军击破 | DGN190–194 要求 6 个，DGN71／75 的组要求 10 个。确认启用字节、空体达成消息和结算／翻牌消费。 [0x036E](../../../protocol/game/server-to-client/NOTI-0x036E.md) | 在 DGN190 首先补齐 `0x001C`、前五次与第六次有效击杀、`0x036E`、`0x0023` 和 `0x0047`。再用差一个和多人情况核启用难度、计量归属、达成受众与实际奖励。 |

## 候选服实机顺序

### 2026-11-30 实机结果

用户在候选服 `91f3e13ac` 验收，客户端为 A21 `1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`，两端使用同一 dev PVF。

| 路线 | ClientVerified 与服务端对账 |
|---|---|
| 普通 DGN88 | 用户确认车辆可见且能正常操作。运行日志确认普通迷宫 0 从 `22428` 开始，`(3,1)` 收到挂载上报，最后完成通关结算。 |
| 任务 `2159` | 用户确认剧情流程符合预期并通关。运行日志确认 Directed 选图进入剧情迷宫 1，首房 `57350` 收到挂载上报，Boss 房 `57356` 完成通关结算。 |

测试角色初始化时，剧情角色任务 `2159` 的剩余目标设为零，客户端显示可交。测试前已在隔离库恢复为剩余一次，进图日志确认为该任务的剧情迷宫。

两条路线中的 `0x013C` 由候选服接收并记录为未注册消息。单人实测说明局内驾驶可进行，多人同步、载具销毁和再生成仍需单独取证。[上报样本](../../../protocol/game/client-to-server/0x013C.md#2026-11-30-单人实机上报)

### 补测步骤

1. 依用户安排使用隔离 A21 环境。普通角色进 DGN88 记录 `22428` 到 `22435` 的换房帧。检查车首次出现、其他房间无车、车辆未被算作清房怪物。
2. 用有任务 `2159` 的角色进 `57350`，记录车的位置及队友能否看见。上车后进 `57351` 清障，分别记录正常离车和车辆被毁。两端记录 `0x013C` 的动作、模板、逻辑格，以及发生同伴状态变化时的其他帧。
3. 记录原房间重访、退出后新一局、任务 `2161` 的无车对照。若参照可达，额外采集独立 `0x0128` 或小地图变化。候选首次进房字节由自动测试固定，跨房驾驶、销毁再生成的原生结果由实机补证。
4. 黄金洞穴先在普通入口只打坏一炉采帧，然后在任务 `1892` 路线比较零炉、部分炉和六炉三种结算。保留双端 `0x0265`、换房与领主死亡掉落记录。独立掉落增益需要可归因的受控对照，单局有没有掉落不足以判定概率。
5. 其余五项按表内各自条件取证。测试使用用户安排的隔离角色和时间窗口。

## 自动验证

| 验证 | 结果 |
|---|---|
| `dotnet build Server/86JP.Server.slnx` | 0 错误，0 警告 |
| dev PVF，Protocol 的 NorthGateStartMap、DungeonEntryCodec、DarkElfRuinsCodec、PartyMoveMapHandler | 81 通过。DGN88 正例覆盖普通和任务 `2159`，负例覆盖普通起点和任务 `2161`，并检查重访帧。 |
| release PVF，Protocol 的 NorthGateStartMap | 4 通过 |
| dev PVF，Application 的 DungeonStructure、HellDungeonEntry、MirrorDungeonEntry、DarkElfRuinsRule | 128 通过 |
| dev PVF，Infrastructure 的 PvfDungeonDefinitionSource 与 PvfDarkElfRuinsContentSource | 26 通过，1 失败。暗精灵遗迹入场测试期望 `3033 × 10`，PVF 读到 `490002384 × 1`。在隔离目录从基线 `d51f0f5b3` 导出源码，用同一 PVF 单独运行该测试，复现相同断言失败。 |
| 变基到 `8044e9dd3` 后复跑上述 dev PVF 协议和应用筛选 | 协议 81 项、应用 128 项通过，均无失败和跳过。 |

添加实现前，DGN88 普通目标房和任务 `2159` 两个初生断言均因对象组为空失败。验证使用工作树内临时目录，日志保存在 `out/459`。
