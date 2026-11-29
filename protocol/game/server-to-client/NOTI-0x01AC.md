# NOTI `0x01AC` `MILEAGE_DATA`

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
| Type | `0x01AC` | 同上 |
| 名称 | `MILEAGE_DATA` | upstream NotiPacketType |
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
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x14]` |
| 1 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x14]` |
| 5 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x10]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D6B1E0` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x01AC）

**ClientStatic / Confirmed**。RVA `0x00D88FB9` 注册，`0x00D6B1F7/0x00D6B200/0x00D6B20C` 依次读 `u8/u32/u32`，消费 9 字节。首值后续未引用。偏移 1 是个人里程余额，写入后由 `0x0072AA59–0x0072ABEE` 取值，拼日文 `0x8D62`「マイレージ」。偏移 5 与 NOTI `0x021A` 偏移 9 共用另一值，含义未证。

**ClientStatic / ContentStatic**。NOTI `0x021A` 从偏移 1、5 取旧值及新值，RVA `0x00D754BD–0x00D75585` 显示差额和余额。该包可切换网吧奖励文案。dev/release 有 `etc/mileageshop.etc`、`etc/mileageshop_chn.etc` 及里程道具，商城客户端也有兑换文案。现行日服获得与兑换入口仍为 **Unknown**。所查 `dstr.dat` SHA-256 `DA151F228267746221F13F598A388479266A8ABF21A0AB542E62753EB5DF43D7`。

**CurrentImplementation**。主线 `9412ff7c4` 的商城钱包为点券和两种代币，未见个人里程快照发送。公会 [CMD `0x02EA`](../client-to-server/0x02EA.md) 是独立的公会里程历史。所查无可归因原帧，复核使用登记 b1 完整镜像，SHA-256 `E5A34BBFCF5F7DA99A71CBE6C4A7D10DD8ED700C68059F2C7DDAFA3F141C0EE8`。
