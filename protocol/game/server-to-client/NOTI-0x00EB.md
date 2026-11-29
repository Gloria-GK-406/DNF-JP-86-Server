# NOTI `0x00EB` `BLOOD_DUNGEON_CLEAR_COUNT`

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
| Type | `0x00EB` | 同上 |
| 名称 | `BLOOD_DUNGEON_CLEAR_COUNT` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局已闭合** — 字段序列与宽度由构包/接收指令逐条读出，无分支、无变长原语。

```text
BodyLength = 2
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 4]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D475D0` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x00EB）

**ClientStatic / Confirmed**。RVA `0x00D5FA46` 注册接收器 `0x00D475D0`。它读取一个 `u16`，零扩展后在 `0x00D475EB` 覆写 32 位全局值 RVA `0x0377AD94` 并返回。在两份登记镜像内按全局 VA 寻找直接引用，各只检出这一处写入。间接或受保护代码仍可能消费该值，未找到 UI 读点。

**ContentStatic / CurrentImplementation**。dev 与 release 的 `worldmap/towers.wdm` 均在亡者峡谷列出无尽祭坛 `11006`、极限祭坛 `11007`，入场表各为 3 次。开发内容的对应 `.dgn` 分别使用 `[blood dungeon]` 类型 1／2，为 15／7 波。开发包还保留 `stackable/event/bloodtower/` 活动道具，`etc/eventnotice.etc` 未找到关联项。服务端 `d949b066c` 使用 NOTI `0x0227` 同步角色每日入场配额，NOTI `0x00D7`、`0x00D2` 管波次，NOTI `0x00D0`、`0x00D1` 管本局结算。见[祭坛现行交付](../../../Document/tasks/altar-dungeons/research-and-implementation.md#L28)。`0x00EB` 未接线，协议页未见原帧，其收件范围、重置周期及当前玩家影响仍为 **Unknown**。

镜像基址 `0x00400000`，RVA 转储 SHA-256 `AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D`，b1 完整镜像 SHA-256 `E5A34BBFCF5F7DA99A71CBE6C4A7D10DD8ED700C68059F2C7DDAFA3F141C0EE8`。
