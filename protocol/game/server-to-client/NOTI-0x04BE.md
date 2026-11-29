# NOTI `0x04BE` `ITEM_DROP_CONTROL`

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
| Type | `0x04BE` | 同上 |
| 名称 | `ITEM_DROP_CONTROL` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 5   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 5 | `bytes` | unknown | — | 接收指令，取自 `[ebp - 4]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00044BD0` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x04BE）

**ClientStatic / Confirmed**。RVA `0x00044BE7` 读固定 `u32 pickedCount + u8 flag`，共 5 字节。`0x00044C18–0x00044C24` 保存服务器快照与本地数量，尾字节用途待证。两份登记镜像一致。[NOTI 0x006C](NOTI-0x006C.md) 的活动配置另设指定物品及每日上限。

**ClientStatic / ContentStatic**。[NOTI 0x0027](NOTI-0x0027.md) 正常拾取成功在 `0x00D85D27–0x00D85D5F` 更新同模板本地计数。两套简中 DSTR `19646` 都有每日拾取上限提示，日语和韩语缺项。已查两套排期未定位对应活动。

**CurrentImplementation**。已获取主线 `8cdeef153` 的 [PR #440](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/440) 保留普通异界共享掉落的既有投影，无本号。两个同版参照仅枚举，归档未定位本通知实帧。

## 待实机补全

- [ ] 字段真实含义（把上表中的 `unknown` 逐个换成有证据的结论）
- [ ] 用真实样本校验 `BodyLength` 规则是否闭合

## 逆向工作日志

<!-- 走过的死胡同也要写：它能避免下一个人重复同样的尝试。 -->
