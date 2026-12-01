# NOTI `0x02FC` `ANCIENT_GATE_VALUE`

<!-- rks:machine:begin -->

> **本区由静态分析自动生成，重新运行会整体覆盖；请勿手工编辑。**
> 需要修正字段含义时改 `patterns/data/meanings/*.tsv`，需要修正布局请改提取器。
> 本区之外的一切内容属于人工区，重新生成不会触碰。

## 身份

| 项 | 值 | 来源 |
|---|---|---|
| Endpoint | Game | 帧协议基线 |
| Direction | Server → Client | 接收注册表普查 |
| Command 族 | `0x00`（NOTI） | 客户端两张注册表的分表证据 |
| Type | `0x02FC` | 同上 |
| 名称 | `ANCIENT_GATE_VALUE` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 4   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 8]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D68E80` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x02FC）

**ClientStatic / Confirmed**。RVA `0x00D8958F–0x00D89596` 注册，`0x00D68E91` 调 `VA 0x027C5310` 只读一个小端 dword，正文固定 4 字节。五个本地分支均写 `VA 0x03A5CEC8/CC`，随后直接返回。`0x01F0FB25–0x01F0FBC9` 用值改变选图狮子图标，`0x01F10009–0x01F10012` 与配置对象 `+0x20` 比较，过线才进入最高显示 100 的百分比格式化。DSTR `31374/31375` 将门写作「古代の扉」，提示队伍通关增加关注、提高下次遇门机会。显示值与实际概率的关系待证。上述指令在 A21 归档镜像 `ClientEvidence/dumps/dnf-dump-20260922-194214-883-23144/DNF-memory-rva.bin` 复核，SHA-256 `AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D`，ImageBase `0x00400000`。

**ClientStatic / Confirmed**。[NOTI 0x001B](NOTI-0x001B.md) 正文偏移 4 于 `0x00D90358` 写同一值。[NOTI 0x0023](NOTI-0x0023.md) 结算 22 字节尾段第二个 dword 于 `0x00D5DDB9` 读取后也写同一值。两个位置前一个 dword 同步独立的 [深渊状态 0x00CF](NOTI-0x00CF.md)。

**ContentStatic / Confirmed**。dev、release 和 upstream 的 `etc/ancientgate.etc` 解码一致。上下限为 `1/100`，`[base rising value]` 为 `5`，`[dungeon type rates]` 为 `2800 8500`，`[guide line value]` 为 `83`。28 个 DGN 包含 14 个选图入口和 14 个带门变体。`[ancient gate pos]` 仅见于配对变体，普通王的遗迹 `33 → 5040`、魂·王的遗迹 `200 → 5047`。配置没有说明 `2800/8500` 的量纲、与基础增量/抽选的关系，也没有公开关注度重置时机。[全图、守护者与装备池核对](../../../Document/tasks/a21-issue-73/acceptance.md)

**日服同期运营资料。** 2016-07-06 公告明确，普通与魂古代在队伍状态下累计通关后能出现古代空间，显式建立的一人队伍也可以。击杀守护者掉购买材料壶，每日每角色首遇才有机会掉装备，魂古代首遇另有双属强魔法石，奖励资格以 06:00 重置。2016-10-12 公告追加队伍关注度 UI 的四档与狮子图标。2016-12-07 为 Season4 Act21。2017-05-31 后才改为角色关注度、放开无队单人资格并把守护者掉落改到结算卡。06:00 的旧版说明限定奖励资格，不能据此推断队伍关注值何时清零。[2016 年 7 月公告](https://arad.nexon.co.jp/news/update_view.aspx?no=7398) · [2016 年 10 月公告](https://arad.nexon.co.jp/news/update_view.aspx?no=7671) · [Act21 公告](https://arad.nexon.co.jp/news/update_view.aspx?no=7822) · [2017 年 5 月改版](https://arad.nexon.co.jp/news/update_view.aspx?no=8177)

**Upstream / 70Reference。** ServerS4A21 `5ea893b6056426d3e0167963d229a2a7efb7376c` 只查到 `PacketTypes.cs`、`PacketTypesA21.cs` 的通知枚举。台服 70 的早期 PVF 和本地 70 服务端可参考普通古代收费，早于该日服玩法。韩服同期开发者说明支持一人队伍和独立奖励，地区参考不裁定日服 A21 的参与者分配和抽选公式。[韩服开发者说明](https://df.nexon.com/community/news/devnote/232288)

**CurrentImplementation。** 主线 `d51f0f5b3` 的选图、结算都在深渊值后固定写零，无本通知接线。此机制与 [远古每日任务 #144](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/144)、[普通地图和难度 #102](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/102)、[深渊 #79](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/79) 分开。反向同号 [CMD 0x02FC](../client-to-server/0x02FC.md) 是公会同盟赠礼历史请求。

**Unknown / 待线证。** 扫描 `protocol/patterns/data/traces` 与 `ClientEvidence/traces` 下 46 个 `.jsonl`／`.log` 文件的方向可识别 JSON 帧，分别核对 199 和 7,837 条 S→C 记录，未发现 `NOTI 0x02FC`。已有普通入场 `001B` 和普通双人结算 `0023` 的对应古代字段为零，尚无古代门场景的写入证据。需要同一队的非零关注度序列、实际出现与未出现的会话、守护者与奖励线证。要确认队伍成员变更与关注度生命周期、两模式累计关系、抽选与重置时点、带门 DGN/坐标如何进入 `001C`/`001D` 线序、材料壶来源和首遇资格在掉落流程的应用点。[普通入场样本 #139](../../patterns/data/traces/a21-reference-entry-bytes-20260825.md) · [普通结算样本](NOTI-0x0023.md#a21-通关结算深渊关注度) · [采样步骤](../../../Document/tasks/a21-issue-73/acceptance.md#待安排的-a21-采样)

2026-12-01 已在隔离服实机采到 CH100 普通和魂·王的遗迹的 [`0023` 零值结算](NOTI-0x0023.md#a21-通关结算古代之门关注度)。两局使用定向卡牌抓包。随后同一 A21 客户端收到探针的 `001B=83`。无队时界面不显示狮子，用户手动创建单人队伍后看到「关注度高」。同一队伍对照 `001B=0` 和 `001B=0 → 02FC=100`，确认独立四字节通知可更新狮子图标。[隔离探针与实机观察](../../../Document/tasks/a21-issue-73/acceptance.md#古代之门注视度隔离探针)
