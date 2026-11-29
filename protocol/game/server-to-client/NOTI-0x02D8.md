# NOTI `0x02D8` `LIMIT_ITEM_INFO`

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
| Type | `0x02D8` | 同上 |
| 名称 | `GROWTYPE_CHANGE_JOB_INFO` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局已闭合** — 字段序列与宽度由构包/接收指令逐条读出，无分支、无变长原语。

```text
BodyLength = 1
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D8BF10` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x02D8）

**ClientStatic / Confirmed**。RVA `0x00D9B1D5` 登记 `0x00D8BF10`。回调只读 `u8`，零扩展后经 `0x00AC9EF0` 写 `CNRDQuestModule+0x338`，未改本地职业或立即重绘。任务模块清理 `0x00A6F417` 将字段置 `-1`，收到 `0xFF` 则写 255。RVA `0x00A51D00 → 0x0101A170 → 0x010172D0` 查询 [活动表](NOTI-0x006C.md)，活动 `0xB4` 的专用分支在 `0x00A51DA6` 比较缓存和本地基础职业。不同返回 1，相同或未设返回 0，结果参与后续任务列表。真实界面变化待验。

**ContentStatic / Confirmed**。dev `[show quest on event] 180` 关联 16 个历史二觉活动任务 `5509–5516/5521–5526/5532–5533`。任务 `5521` 文案写活动期间可改选转职。活动下发时点及职业值仍待真实帧。

**CurrentImplementation / ClientVerified**。已获取主线 `8bc0f5a7b` 的 [转职书 `0x01F7`](../client-to-server/0x01F7.md) 和 [金币改职 `0x0310`](../client-to-server/0x0310.md) 保留基础职业，并通过回执及角色、技能和任务投影刷新。 [#406 实机记录](https://github.com/Gloria-GK-406/DNF-JP-86-Server/blob/b18a25f96/Document/tasks/a21-issue-406/verification.md) 覆盖两册、金币、旁观端特效及重登，未见需要本通知。ServerS4A21 本号仅有枚举。[同号 CMD](../client-to-server/0x02D8.md) 属独立领地战。
