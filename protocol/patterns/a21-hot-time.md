# A21 分段热时与疲劳 Buff

## 专用协议候选

**ClientStatic · High。** 用 [A21 身份普查](data/census-identity.py) 复跑 `ClientEvidence/dumps/dnf-dump-20260922-194214-883-23144/DNF-memory-rva.bin`。镜像 SHA-256 为 `AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D`，对应客户端 SHA-256 为 `1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`。直连注册、两族转发和构包判据见 [A21 普查锚点](data/probes/a21-census-anchors.md)。

| ServerS4A21 枚举线索 | 该 A21 镜像的普查结果 |
| --- | --- |
| S→C NOTI `0x045E` `BURNING_TIME_BUFF` | 未检出接收注册。同表邻号 `0x045D` 和 `0x045F` 均已识别 |
| S→C NOTI `0x046B` `RENEWAL_HOT_TIME_EVENT` | 未检出接收注册 |
| C→S CMD / S→C CMD `0x0489` `RENEWAL_HOT_TIME_EVENT` | 未检出构包点及同号应答注册 |
| S→C NOTI `0x0491` `HOT_TIME_DATE_UI_EVENT_UNIV` | 未检出通知注册。同号 [CMD `0x0491`](../game/client-to-server/0x0491.md) 属于 PvP 活动账号 |

本次普查覆盖 943 个直接注册调用、272 个 CMD 转发调用、302 个 NOTI 转发调用，三类共得到 671 个 CMD 和 839 个 NOTI 接收身份，未解析注册为 0。构包端识别 1,411 个 MakeHeader 调用，解析 1,391 个。以上阴性结果限于已知锚点和此镜像，仍需同版活动启用样本确认是否走通用通知或其他路径。上游枚举值仅用于检索，当前无相应的 A21 布局记录。

**ClientStatic / ClientVerified（显示字段限定）。** [NOTI `0x0025`](../game/server-to-client/NOTI-0x0025.md) 已定位疲劳值 Buff（`+0x15`）和疲劳值燃烧奖励（`+0x26`），既有实机改值证实两个分项能显示。尚无活动样本将任一字段关联到 #509 的期次、分段或经验入账。[NOTI `0x0024`](../game/server-to-client/NOTI-0x0024.md) 的后两个字段业务语义仍未知。[NOTI `0x01EB`](../game/server-to-client/NOTI-0x01EB.md) 与 [CMD `0x0233`](../game/client-to-server/0x0233.md) 已确认用于疲劳加速路径。

**WireCaptured / ClientVerified（活动流程）。** 归档抓包和实机记录未找到可配对的 #509 开启、阶段推进或过期样本。原生入口、阶段与属性同步仍待取证。[三方证据、主线覆盖和验收步骤](../../Document/tasks/a21-activity-509/README.md)

## 当前候选的既有协议

**CurrentImplementation。** GM 开启后使用 [日历 `0x006C`](../game/server-to-client/NOTI-0x006C.md) 公布活动。首次入图或换房按普通 [疲劳 `0x0024`](../game/server-to-client/NOTI-0x0024.md) 投影最终余额。实际结算的热时经验合入 [`0x0023`](../game/server-to-client/NOTI-0x0023.md) 的 i10（body +57）。

启用可选属性投影时，使用通用角色 Buff [`0x01E8`](../game/server-to-client/NOTI-0x01E8.md) 和 [`0x01E9`](../game/server-to-client/NOTI-0x01E9.md)。测试 PVF 在 `etc/variousbufflist.etc` 追加 JP86 候选编号 29051–29055。候选以 174 的定值四维、1079 的技能等级和冷却效果名，以及 169 的应用生命周期为内容参照。入图及换房读取当前阶段，GM 启停、窗口切换、疲劳日刷新和回城重新对齐这些编号。当前协议和内容检查无法验证客户端实际应用四维、技能等级和冷却，待配套 PVF 实机复核。
