# NOTI `0x028A` `RAID_INOUT_SYSTEM`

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
| Type | `0x028A` | 同上 |
| 名称 | `RAID_INOUT_SYSTEM` | upstream NotiPacketType |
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
| 0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x34]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D76C50` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x028A）

**ClientStatic / Confirmed**。VA `0x011894B9–0x011894C5` 注册回调 `0x01176C50`，对应上表 RVA `0x00D76C50`。VA `0x01176C84` 只读一个 `u32 raidNumber`，`0x01176C96 → 0x00C236D0` 按团对象首 DWORD 查缓存。无对象即返回。`0x01176CE9` 取得本地当前团，目标等于当前团时取 DSTR `0x7D44`「邀请的角色无法加入[%s]攻坚队」，其他命中取 `0x7D42`「当前角色无法加入[%s]攻坚队」。VA `0x01176DB1` 以已缓存团名格式化并显示系统窗口 `0x209`。

**CurrentImplementation / ClientStatic**。 [NOTI `0x024F`](NOTI-0x024F.md) 和 [NOTI `0x0250`](NOTI-0x0250.md) 使用同一团对象缓存，负责目录及成员投影。离团和重入分别走 CMD `0x029A/0x029D` 及所需快照，当前 [攻坚首版](../../../Document/tasks/anton-raid/design.md#L386) 不发本提示。已获取主线 `20673b082` 及两个参照均未见本通知发送。现有证据只闭合拒绝提示及其团号，原生哪种拒绝、收件者和发送阶段待证。
