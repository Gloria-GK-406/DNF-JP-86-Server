# NOTI `0x03FE` `BUY_COUNT_INFO_SECOND`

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
| Type | `0x03FE` | 同上 |
| 名称 | `BUY_COUNT_INFO_SECOND` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局已闭合** — 字段序列与宽度由构包/接收指令逐条读出，无分支、无变长原语。

```text
BodyLength = 4
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 4]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D62510` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x03FE）

**ClientStatic / Confirmed**。RVA `0x00D892DC–0x00D892EA` 注册 `0x00D62510`，`0x00D6251F` 仅读 `u32 purchaseCount`，`0x00D6252A` 写缓存后返回。窗 `0x2D6` 的 `0x00B0E68F–0x00B0E6C8` 读计数与上限，格式化 `0x11D08`。达到上限时该渲染分支清本地显示值和缓存。此动作只涉及客户端显示，服务器规则及到账待证。两份登记镜像一致。

**ContentStatic / CurrentImplementation**。两套 PVF 的 `chn_BuyCountGiftSecond.evt` 与 `chn_BuyCountGiftItemSecond.xui` 配同一活动，第 2–5 次各一件奖，商品名单不同。简中 DSTR `72968` 是保护券累购次数，日文为残缺中文。已获取主线 `c17afb271` 无本通知，[NOTI 0x03F3](NOTI-0x03F3.md) 为第一期，[NOTI 0x0344](NOTI-0x0344.md) 为普通限购，另有同号 [婚房 CMD](../client-to-server/0x03FE.md)。ServerS4A21 仅枚举，归档未定位实帧。

## 待实机补全

- [ ] 字段真实含义（把上表中的 `unknown` 逐个换成有证据的结论）
- [ ] 用真实样本校验 `BodyLength` 规则是否闭合

## 逆向工作日志

<!-- 走过的死胡同也要写：它能避免下一个人重复同样的尝试。 -->
