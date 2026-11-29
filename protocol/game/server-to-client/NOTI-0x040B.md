# NOTI `0x040B` `TERA_PIECE_CLEAR_INFO`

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
| Type | `0x040B` | 同上 |
| 名称 | `TERA_PIECE_CLEAR_INFO` | upstream NotiPacketType |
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
| 0 | 4 | `bytes` | unknown | — | 接收指令，取自 `[ebp - 0x808]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D68DF0` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x040B）

**ClientStatic / Confirmed**。RVA `0x00D8940C–0x00D8941E` 登记 `0x00D68DF0`，`0x00D68E16` 一次读 4 字节。`0x00D68E1B–0x00D68E3F` 把小端 `i32 clearCount` 交 DSTR `0x11D21` 的 `%d`，经 `0x01660620` 提交系统聊天，仅显示。两份登记镜像一致。

**ContentStatic / CurrentImplementation**。两版中文均写「冒险家已经通关了%d次坠落的泰拉遗迹！」，韩文同义，日文是数字占位。两套 PVF 保留活动排名配置与亡者峡谷入口资格证 `10004114`，现行地下城索引未定位该活动。已获取主线 `8cdeef153` 无本通知，[同号 CMD](../client-to-server/0x040B.md) 属台服占卜。ServerS4A21 与第三方同版只见枚举，归档未定位实帧。

## 待实机补全

- [ ] 字段真实含义（把上表中的 `unknown` 逐个换成有证据的结论）
- [ ] 用真实样本校验 `BodyLength` 规则是否闭合

## 逆向工作日志

<!-- 走过的死胡同也要写：它能避免下一个人重复同样的尝试。 -->
