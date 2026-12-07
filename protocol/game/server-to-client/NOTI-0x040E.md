# NOTI `0x040E` `PHOENIX_WEAPON_EVENT_DATA`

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
| Type | `0x040E` | 同上 |
| 名称 | `PHOENIX_WEAPON_EVENT_DATA` | upstream NotiPacketType |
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
| 0 | 4 | `bytes` | unknown | — | 接收指令，取自 `[ebp - 4]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00B408B0` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

本协议尚无观察记录。取得样本后按 `<type>-<日期>-<序号>.hex` 存入同级 `samples/`，
并在此说明产生它的客户端动作。证据规则见 [evidence.md](../../evidence.md)。

## 待实机补全

- [ ] 字段真实含义（把上表中的 `unknown` 逐个换成有证据的结论）
- [ ] 用真实样本校验 `BodyLength` 规则是否闭合

## 逆向工作日志

<!-- 走过的死胡同也要写：它能避免下一个人重复同样的尝试。 -->

### 2026-12-04 凤凰武器窗口

**ClientStatic / Confirmed。** A21 窗口分派 `0x0135F02B`–`0x0135F05C` 比较动作 `0x4E47/0x4E48` 后分别请求 `0x1DC/0x1DD`。构造器 `0x00B42210/0x00B42160` 读取 `UI/Event/chn_phoenix_2014/phoenix.xui` 与 `phoenixChange.xui`。`VA 0x02A1BF60` 的脚本导入诊断指向 `Event/chn_event/chn_PhoenixWeapon.evt`。窗口 ID、资源关联与动作分派已有静态证据，当前客户端地图中可点击的原生入口待验证。

通知入口 `0x00B408B0` 查找 `0x1DC` 后调用 `0x00B40760`。该方法一次读 4 字节，按四个 u8 分别更新连续进度字段。其中偏移 0 和 1 分别与 EVT 的前两个门槛比较，偏移 2 参与第二个领奖区域的控件门控。字段真实业务状态及其他时间段的变体待线样本。

关联客户端操作见 [领奖 0421](../client-to-server/0x0421.md)、[角色确认 0422](../client-to-server/0x0422.md)、[邮寄 0423](../client-to-server/0x0423.md)、[期限 0424](../client-to-server/0x0424.md)、[武器兑换 0425](../client-to-server/0x0425.md)。

地址默认使用 RVA。镜像版本见 [本地首版与实机步骤](../../../Document/tasks/a21-activity-542/README.md)。
