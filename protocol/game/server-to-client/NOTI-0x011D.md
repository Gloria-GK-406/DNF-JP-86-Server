# NOTI `0x011D` `ROUTING_RESULT`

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
| Type | `0x011D` | 同上 |
| 名称 | `ROUTING_RESULT` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 6   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 3]` |
| 1 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 8]` |
| 2 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 8]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D48DB0` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x011D）

**ClientStatic / Confirmed**。RVA `0x00D5FB04` 注册接收器 `0x00D48DB0`。RVA `0x00D48DC3` 先读分支 `u8`。分支 `0` 从 `0x00D48DE2/EB` 读剩余字段，分支 `1` 从 `0x00D48EEB/EF4/EFF/F08` 读剩余字段。

| 分支 | A21 已确认的正文消费 | 界面动作 |
| --- | --- | --- |
| 0 | `u8 branch + u8 code + u32 worldObjectId`，6 字节 | 关闭 `0x18B`，错误 `0` 显示全员放弃，`1` 显示分配失败 |
| 1 | `u8 branch + u8 memberSlot + u32 worldObjectId + u8 container + u16 inventorySlot`，9 字节 | 取已有窗口或打开 `0x18B`，在 `0x020685C0` 切到状态 2。胜者本地查询容器及物品槽 |
| 其他 | 1 字节 | 直接返回 |

**ClientStatic / ContentStatic**。RVA `0x0206A39B–0x0206A483` 按队伍槽位查找获得者，使用日文资源 `0xB478`、`0xB47C` 显示获得装备。失败资源为 `0xB47A`、`0xB47B`。dev `dstr.dat` SHA-256 `DA151F228267746221F13F598A388479266A8ABF21A0AB542E62753EB5DF43D7`，日文 `FILE/104`。同一流程关联 [NOTI `0x011C` 专窗](NOTI-0x011C.md#a21-静态复核s2c-noti-0x011c) 和 [CMD `0x012C` 选择](../client-to-server/0x012C.md)。收件范围、真实线长及相邻库存同步待原帧。

### #458 地面对象和胜者背包查询

**ClientStatic / Confirmed**。两分支均把 `worldObjectId` 交给场景查找器 `0x0150FC20(0x121, id, 1)`。失败在 `0x00D48E60` 调 `0x0134CEF0(0)` 清对象 `+0x1139`。普通拾取构包后于 `0x012FE7D2` 置同一标记，地面交互候选查询 `0x0150FB6E` 跳过已置位对象。成功在 `0x00D48F63` 对找到的对象调用虚方法 `+0x70(0)`。失败能清本地候选标记，服务端是否保留原物并接受再拾取仍为 **Unknown**。

**ClientStatic / Confirmed**。成功分支在 `0x00D48F7F–0x00D48F98` 将队伍槽解析成身份并与本地角色比较。胜者路径在 `0x00D48F9A–0x00D48FC4` 以偏移 6 的 `u8` 选容器（`0x01248AC0`），以偏移 7 的 `u16` 查该容器已有的物品（`0x012EE6C0`），再传给 `0x00A75B80(0x0F, item)`。成功正文未读取一份可用于建档的装备详情。后续原帧应记录库存到达时点，并核对赢家本地槽位、未获奖端和服务端存储。

**ClientStatic / Confirmed**。以上结果分支没有读取队员点数，`0x0206A39B–0x0206A483` 以胜者队伍槽渲染角色名和获得装备文案。若原生多需求另外播报点数，需要定位对应的消息和客户端消费路径。 [#458 取证边界](../../../Document/tasks/a21-followup-458/TaskContract.md#取证结果与接入边界)

登记 A21 RVA 镜像基址 `0x00400000`，SHA-256 `AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D`。

**CurrentImplementation（本服规则）。** 胜者先收 `0x000E` 库存更新，再向参与者发本结果。全放弃返回 0；胜者满包返回 1 并保留地面物。多人需求时在结果后复用 `0x01F7` 模式 2 发送一行系统栏点数。[隔离服验收](../../../Document/tasks/a21-followup-458/user-test.md#掷点版隔离服验收)
