# NOTI `0x045F` `ALL_USER_GROWUP`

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
| Type | `0x045F` | 同上 |
| 名称 | `ALL_USER_GROWUP` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 51   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 51 | `bytes` | unknown | — | 接收指令，取自 `[ebp - 0x27]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x002D47E0` |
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

### 全民成长窗口数据（#531）

**ClientStatic / Confirmed**。A21 内存镜像 `ClientEvidence/dumps/dnf-dump-20260906-224501-769-42528/DNF-memory-rva.bin`，
SHA-256 `C85A7AE834F6FC32F5AF69026690908D6A0D15C80F9DEAAEB91AE8D3AA3C9BBB`。
RVA `0x002D47E0–0x002D4852` 读 0x33 字节局部块，查找窗口 `0x0334` 后交给 `0x002D3F20`。
窗口处理从块起点 `+0` 读一字节使能值，供 [CMD 0x0477](../client-to-server/0x0477.md#全民成长窗口操作531)
构包前检查。`+9` 与 `+0x0D` 参与分组行的状态判断，`+0x12` 的四字节值参与一组行的阈值比较，
窗口读取从 `+0x16` 开始的一段文本。原生下发时机、无窗口对象时的完整流程、位的业务归属和整帧长度仍待采样。

[期次对照及切换／结束取证](../../../Document/tasks/a21-activity-531/README.md)
