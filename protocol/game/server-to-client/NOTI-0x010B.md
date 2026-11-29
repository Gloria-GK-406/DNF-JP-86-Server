# NOTI `0x010B` `VICTORY_INFO`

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
| Type | `0x010B` | 同上 |
| 名称 | `VICTORY_INFO` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 8   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 8]` |
| 4 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 4]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D8AB20` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x010B）

**ClientStatic / Confirmed**。RVA `0x00D9ADC5–0x00D9ADD3` 注册 `0x00D8AB20`。RVA `0x00D8AB32/3B` 连续读取两个 `u32`，固定消费 8 字节。RVA `0x022D0FC0` 将其依次写入势力战子对象 `+0x1D8/+0x1DC`，RVA `0x022CFCE0` 按阵营 `1/2` 分别取值。[NOTI `0x0084` END_ASSAULT](NOTI-0x0084.md) 的 RVA `0x00D46BBF/0x00D46C1E/0x00D46C31` 取同一子对象。

**ClientStatic / ContentStatic**。RVA `0x0223D570–0x0223D688` 按两方读取 `raw`，阶段非零时显示 `raw + 1` 的「連勝挑戦」及「能力値」比例。RVA `0x022D00B0` 和 `0x022D0E80` 以角色所属阵营的对应值参与属性计算。dev 与 upstream-ref 的日文 DSTR `0x4B2B–0x4B2D` 资源一致，明示连胜疲劳阶段与能力扣减。两份 PVF 的 `etc/power.etc` 中 `[straight victory penalty]` 一致。RVA `0x027EAE14` 查 `raw` 未超过上限的首行，超出全部上限用末行，`0x0160A594–0x0160A5B0` 取第三列算能力比例。例如 `raw=10` 对应下一次第 11 场连胜挑战，能力比例 95%。

**CurrentImplementation / Unknown**。S4A21 只见枚举，主线 `d949b066c` 无生产者，已核归档未见原帧。现行日服是否开放关联玩法，以及实际发送时点待证。

登记 RVA 镜像基址 `0x00400000`，SHA-256 `9377C89C378751DD49D8B34DE71281B0885E3BEA6B2B00BA7859E30D9C2C0584`。
