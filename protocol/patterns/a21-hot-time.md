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

**ClientStatic / ClientVerified（显示字段限定）。** [NOTI `0x0025`](../game/server-to-client/NOTI-0x0025.md) 已定位疲劳值 Buff（`+0x15`）和疲劳值燃烧奖励（`+0x26`），既有实机改值证实两个分项能显示。尚无活动样本将任一字段关联到 #509 的期次、分段或经验入账。[NOTI `0x01EB`](../game/server-to-client/NOTI-0x01EB.md) 与 [CMD `0x0233`](../game/client-to-server/0x0233.md) 已确认用于疲劳加速路径。

## 原生阶段提示与角色着色

**ClientStatic · Confirmed（消费者与提示）。** 使用上文同一 A21 镜像和隔离客户端 `dstr.dat`（SHA-256 `da151f228267746221f13f598a388479266a8abf21a0ab542e62753eb5df43d7`）。按 SC01 解码日文 `FILE/104/1042`，`0x0C1A` 是热时阶段与两个进度数字的格式，`0x0C17` 是距下一阶段还需消耗多少疲劳的提示。

- **疲劳输入。** [NOTI `0x0024`](../game/server-to-client/NOTI-0x0024.md) 在 RVA `0x00D852EF` 读取 body `+8 u16`，调用 `0x015DC430` 写当前角色 `+0x320`。选角成功也走这个写入器。getter `0x015DC2F0` 取该字段，`0x0123DA70` 倒序搜索每条 44 字节的阶段表，比较表项首个 `u16`。
- **阶段和进度。** RVA `0x00F6A4D0–0x00F6A652` 读取角色字段并查询阶段。`0x0123EA10` 计算下一阶段阈值减当前值，绘制分支计算下一阶段阈值减本段阈值，并分别作为 `0x0C1A` 的分子和分母。提示显示本段还差多少疲劳以及本段区间需要多少疲劳。
- **角色着色。** 同一写入器比较更新前后的阶段，经 RVA `0x015DC622 → 0x014469B0` 刷新角色效果。绘制分支在 `0x013ADE52–0x013ADF0F` 从阶段表项读取颜色相关字段并组装渲染参数。

**ClientStatic / ContentStatic。** A21 的日历身份分派在 RVA `0x0101A3D7–0x0101A3EC` 以 `EventId−15` 查跳表。身份 `15` 落到 `0x0101A3F3`，按状态添加热时模式 `1` 或 `3`，关闭路径移除模式。查询阶段的 `0x0123DA70` 明确要求其中一个模式已开启。日服参照的 `etc/(f)serverparameter.etc` 在 `[burning fatigue event param]` 有零阶段、五个阶段以及结束行，五段阈值和经验栏与当期日服公告一致。现行的普通、`(f)` 和 `(r)` 三份文件均有这张表，内容各异。

**CurrentImplementation。** 期次启用原生显示并匹配测试 PVF 时，`0x006C` 额外投影无详情身份 `15`，`0x0024 +8` 投影同一期的角色累计。选角在 `0x006C` 后恢复进度。超过上限时用结束行，停用或到期时移除身份并同步零值。配套 PVF 按 A21 实际读取的 14 个 token 写一行，只提供门槛和经验百分比。角色着色字段置零，经验结算、疲劳恢复与属性 Buff 由各自的既有路径负责。

**ClientVerified（入口位置限定）。** 1123 实机确认疲劳条附近出现原生热时阶段提示。该样本的剩余疲劳为 162/188，服务器期次账本已实扣 8 点，旧配套 PVF 却显示第 3 段、166/174。用只读探针对照，客户端内存把 70 个 token 当作五行，实际门槛为 `0,0,0,0,174`。这与 14 token 行宽吻合，旧配套表使用的 10 token 行宽已修正。修正后阶段和退出仍须实机复测。[三方证据与验收步骤](../../Document/tasks/a21-activity-509/README.md)

## 当前候选的既有协议

**CurrentImplementation。** GM 开启后使用 [日历 `0x006C`](../game/server-to-client/NOTI-0x006C.md) 公布活动。首次入图或换房按普通 [疲劳 `0x0024`](../game/server-to-client/NOTI-0x0024.md) 投影最终余额。实际结算的热时经验合入 [`0x0023`](../game/server-to-client/NOTI-0x0023.md) 的 i10（body +57）。

启用可选属性投影时，使用通用角色 Buff [`0x01E8`](../game/server-to-client/NOTI-0x01E8.md) 和 [`0x01E9`](../game/server-to-client/NOTI-0x01E9.md)。测试 PVF 在 `etc/variousbufflist.etc` 追加 JP86 候选编号 29051–29055。候选以 174 的定值四维、1079 的技能等级和冷却效果名，以及 169 的应用生命周期为内容参照。入图及换房读取当前阶段，GM 启停、窗口切换、疲劳日刷新和回城重新对齐这些编号。当前协议和内容检查无法验证客户端实际应用四维、技能等级和冷却，待配套 PVF 实机复核。
