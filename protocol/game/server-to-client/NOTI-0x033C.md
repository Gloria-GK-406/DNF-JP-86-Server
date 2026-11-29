# NOTI `0x033C` `CERASHOP_BONUS_ITEM`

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
| Type | `0x033C` | 同上 |
| 名称 | `CERASHOP_BONUS_ITEM` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 13   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x11]` |
| 1 | 12 | `bytes` | unknown | — | 接收指令，取自 `[ebp - 0x10]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D8B200` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x033C）

**ClientStatic / Confirmed**。RVA `0x00D9AF41–0x00D9AF4F` 注册 `0x00D8B200`。`0x00D8B21A` 读 `u8 flag`，为零停止，正文 1 字节。非零在 `0x00D8B22E` 再读 `i32 displayMode + i32 itemTemplateId + i32 itemNumber`，正文 13 字节。原生日志确认后两项是道具模板与数量，模板 `-1` 跳过展示。双登记镜像一致。

**ClientStatic / Confirmed**。`0x00739F30` 创建展示对象，模式 3 在 `0x00739FA9–0x00739FF5` 用第三个 dword 渲染 DSTR `0x11646` 的剩余抽奖次数。商城窗 `0xF3` 的队列使用「商城购物有礼活动」等文案。日文资源为残缺中文，回调未见背包写入。

**ContentStatic / CurrentImplementation**。两套 PVF 有 `etc/chn_cerashop_multibonus.etc` 的购物回馈、抽奖与一加一赠品。另有 [魔锤及等量礼盒](../../patterns/data/probes/a21-hammer-bundles-20260909.md)，已获取主线 `c17afb271` 用组合商品和普通库存投影发货。该实现无本活动通知接线。ServerS4A21 与第三方同版只见枚举，归档未定位实帧。

## 待实机补全

- [ ] 字段真实含义（把上表中的 `unknown` 逐个换成有证据的结论）
- [ ] 用真实样本校验 `BodyLength` 规则是否闭合

## 逆向工作日志

<!-- 走过的死胡同也要写：它能避免下一个人重复同样的尝试。 -->
