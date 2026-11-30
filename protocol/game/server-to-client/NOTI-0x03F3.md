# NOTI `0x03F3` `KARON_LETHE_FREE`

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
| Type | `0x03F3` | 同上 |
| 名称 | `BUY_COUNT_INFO` | upstream NotiPacketType |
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
| 0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 4]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D62540` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x03F3）

**ClientStatic / Confirmed**。RVA `0x00D8934E–0x00D8935C` 注册 `0x00D62540`，`0x00D6254F` 只读一个小端 `u32`。有本地角色时在 `0x0071BCF0` 保存，结合活动状态与计数变化更新 UI 标志。`0x00B0EB68` 在累购奖励窗 `0x2D5` 读取并从下一档查可显示奖励。本回调仅投影展示状态，两份登记镜像一致。

**ContentStatic / CurrentImplementation**。`0x00B0F32C/0x00B0F47B` 分别加载 `chn_BuyCountGift.evt` 和 `chn_BuyCountGiftItem.xui`。dev 活动表配置第 2–11 次累购奖励，含 `10008753`「2016年春节礼包二重礼盒」。upstream 同表两段为空。[NOTI 0x03FE](NOTI-0x03FE.md) 的保护券累购另有缓存和窗口，[NOTI 0x0344](NOTI-0x0344.md) 为主线普通点券商城限购。已获取主线 `c17afb271` 无本活动通知，同号 [CMD](../client-to-server/0x03F3.md) 属婚礼。ServerS4A21 和第三方同版只见枚举，归档未定位实帧。
