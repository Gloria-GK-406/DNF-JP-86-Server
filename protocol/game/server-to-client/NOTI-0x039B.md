# NOTI `0x039B` `UPGRADE_CARRY_GOLD`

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
| Type | `0x039B` | 同上 |
| 名称 | `UPGRADE_CARRY_GOLD` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 1   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | 角色金币携带及普通拍卖上架的共用绝对档位 | Confirmed | ClientStatic A21 VA 0119144D–01191466，写入 03B3E00C，取自 `[ebp - 1]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D91440` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 档位与客户端消费者（#418）

**ClientStatic / Confirmed。** 以下地址为 VA，基址 `00400000`。上游目录原生 DNF.exe
SHA-256 为 `1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`。
读指令使用 `ClientEvidence/binaries/DNF.unpacked-b1-full-e5a34bbf.exe`，SHA-256
`E5A34BBFCF5F7DA99A71CBE6C4A7D10DD8ED700C68059F2C7DDAFA3F141C0EE8`。

- VA `01191440..0119153A` 读取一个 `u8` 到 `[03B3E00C]` 后更新背包的升档入口。
  在角色存在、等级至少 60 且档位小于 4 时启用。此路径只消费一个 body 字节。
  [升档应答](../client-to-server/0x03BA.md) 的成功分支也写同一状态。
- VA `015A8AC9..015A8B16` 从背包升档操作检查当前档位与 500 万余额。
  VA `00F3350D..00F337AD` 显示当前值、下一档和确认费用。两份 `dstr.dat` 的
  资源号 `0x11729..0x1172E` 与 `0x1194C..0x11954` 语义一致。
- 携带消费者 VA `025B19C0..025B19E4` 在 1 至 4 档使用 VA `035D71DC` 表。
  普通物品拍卖上架 VA `0232F182..0232F1A2` 在 0 档使用 4 亿，其他档使用 VA
  `035BC7E8` 表，比较起拍价与一口价。VA `0232F491..0232F4E5` 先把按件输入换算为整组
  价格再比较。两张表的 1 至 4 档均为 5、6、7、8 亿。竞标人独立额度仍为 **Unknown**。

**PVF。** dev `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`
与 upstream-ref `8FA275A3FC91B482D66A2DCD744ACF3D309BA95EADC23BBBB0C209E9C2DEDFD7`
的 `etc/(r)goldlimitbylevel.etc` 一致。基础携带上限 59 级 3.5 亿，60 至 99 级 4 亿。
升档定价和四档上限的证据来自客户端指令和本地化表。upstream-ref 的 `dstr.dat` SHA-256
为 `60E9857773831B341BAE0D490FCAEAF0AF184B9776717E2FCF293E1BC7F92F10`，dev 为
`DA151F228267746221F13F598A388479266A8ABF21A0AB542E62753EB5DF43D7`。

**CurrentImplementation。** 一字节绝对档位 0 至 4，升档成功与选角进入时各发一次。
选角阶段在 [00/0331](NOTI-0x0331.md) 后发送，0 档也投影以重置同一客户端内切换角色的状态。
自动 TCP 测试验证选角投影。2026-11-30 A21 用户验收确认升档后显示新上限、重登恢复以及同账号切角色后各用自身档位。
[实机验收](../../../Document/tasks/a21-issue-418/a21-user-test.md)
