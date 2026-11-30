# NOTI `0x02F1` `ADVANCE_ALTAR_STAGE_INFO`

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
| Type | `0x02F1` | 同上 |
| 名称 | `RAID_OTHER_CHANNEL_CHARAC_NAME_CHANGE_LOG` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 9   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x137]` |
| 1 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x14c]` |
| 3 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x135]` |
| 4 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x136]` |
| 5 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x144]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00672FF0` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x02F1）

**ClientStatic / Confirmed**。RVA `0x00673066/72/80` 读 `u8 + u16 + u8 n`，`0x006730BF/CB` 读每行 `u8 worldCode + i32 changedAtUnixSeconds`，回边 `0x006732E9`。正文共 `4+5n` 字节，空表 4 字节。前缀两字段在回调内读后即弃。结合 `0x00671C7D–0x00671CC4` 发出的 `0x0331` 模式 1 和 `0x008271D0` 的跨频道目标检索，前缀解释为目标频道和频道内用户 ID 的置信度为 High，实际回填值待采。

**ClientStatic / Confirmed**。RVA `0x00673A69/81` 在同一更名履历窗登记 [NOTI 0x02DD](NOTI-0x02DD.md) 和本通知。`0x00673052` 先清列表，`0x00673236–0x00673275` 按接收序号插入，正文消耗和空表刷新互相独立。行显示本地日期 `YYYY.MM.DD` 与 `DSTR 0x11814+worldCode` 对应的区服，姓名栏为空。`0x01FCCF53–0x01FCCF76` 从资料对象取频道和用户 ID 打开履历。模式 2 同窗入口附近另开称号簿，模式 0/3 另有普通资料和 PvP 资料调用点。同频道走 [CMD 0x0008](../client-to-server/0x0008.md) 模式 5。

**CurrentImplementation**。已获取主线 `c17afb271` 中 [PR #435](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/435) 已交付改名，持久层记录角色 ID、旧名、Unix 秒和保留标记。区服字段、履历列表 API、同频道模式 5 与跨频道模式 1 均无现行接线。ServerS4A21 的跨频道请求和本通知只见枚举，同频道模式 5 仅回空表。归档未定位本通知帧。
