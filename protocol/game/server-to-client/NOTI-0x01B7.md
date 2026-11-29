# NOTI `0x01B7` `MAX_EQUIP_LEVEL`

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
| Type | `0x01B7` | 同上 |
| 名称 | `MAX_EQUIP_LEVEL` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 2   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x808]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D689E0` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x01B7）

**ClientStatic / Confirmed**。RVA `0x00D88FD3–0x00D88FDF` 注册 `0x00D689E0–0x00D68B26`。`0x00D68A04` 读两字节并按有符号扩展，`0x0123D0B0` 写状态对象 `+0xF44`，某些场景强制清零。正值在 RVA `0x00D68A4D/0x00D68AB8` 选日文 DSTR `0x6A16/0x6A15`。文案指持有穿戴等级被调整的装备，于是可穿该等级以内其他装备，并注明不与霸王契约叠加。

**ClientStatic / Confirmed**。`0x0123D0A0` 读该值，`0x00AE7733–0x00AE777C` 比较 `角色等级 < 装备要求等级 ≤ 补偿上限`，所需减免与既有契约减免取较大，不相加。线上值为绝对等级上限。

**CurrentImplementation / Unknown**。主线穿戴判定使用角色等级、PVF 与有效霸王契约，单件实例有 `EmancipateEquipmentLevel` 字段且随库存编码，未查到当前判定读取或本通知接线。现行取得、来源装备、多件规则和原生下发仍待证。dev `dstr.dat` SHA-256 `da151f228267746221f13f598a388479266a8abf21a0ab542e62753eb5df43d7`。

登记 A21 b1 镜像基址 `0x00400000`，SHA-256 `CA7ECA4E7A3701B7FC8E259115AEB28502778A33DF73EED3D501DDEEAE388D14`。
