# #56 达芙妮装扮转换与衣柜取证

## 范围与交付

- [Issue #56](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/56) 是时装系统父议题。[更新评论](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/56#issuecomment-7240516947) 关联普通分解和属性、染色子项。本轮处理达芙妮的 `0x0320` 两种模式，并核衣柜的原生入口。穿戴、期限、套装效果及既有合成器的全量验收属于父议题的范围。
- `task/a21-followup-56` 的起点 `d51f0f5b367f137ff3db275be73098bd74918fa8` 与取证时远端 `main` 一致。主线证据已覆盖[普通分解](../../../protocol/game/client-to-server/0x00CA.md)、[属性箱](../../../protocol/game/client-to-server/0x01CC.md)、[染洗色](../../../protocol/game/client-to-server/0x01F3.md)和[八件装扮合成器指定路径](../../../protocol/game/client-to-server/0x0447.md)。[活动分解](../../../protocol/game/client-to-server/0x01C2.md)仍只有历史配置证据。
- 两种转换分别对账材料、产出、属性、徽章及失败。规则与原生响应闭合时接入现有事务并独立自动验证。当前缺口按证据提交，实机另约。交付边界是独立工作树上的本地提交。测试输出、临时库与端口均隔离，客户端及共享服务按原安排运行。

## 达芙妮转换

**现行达芙妮菜单缺少启用条件。** A21 保留两页转换窗和报文读写代码，dev 与 upstream PVF 都缺少转换菜单需要的 NPC 服务标签。当前实机菜单里的「分解时装」走普通分解。六件和一件转换的字段、客户端地址、现行内容及旧日服参照见 [CMD 0x0320](../../../protocol/game/client-to-server/0x0320.md)。

接入前需要闭合单件额外类型条件、两模式的实际扣料和产物选择、同款能否重出、限期及镶嵌限制、属性索引的合法值、产物的两项未明标量、两块的实发值及拒绝原因。客户端确认文案证明孔位初始化提示，具体孔色、原徽章的去向及产物颜色的保留规则须有资产对账。本轮提交协议证据和取证步骤，`0x0320` 仍未注册。

结算路径可沿用 `GameAvatarCompoundPlusCommandHandler` 的 `ICommandWorkUnits.WriteResultAsync` 和 `AvatarCompoundDomainService` 的权威装扮槽、`ItemContainerOperations`、`IItemLifecycleDomainService` 及槽位登记能力。`0x0320` 的材料和产物规则属于转换业务。实现时以事务内的槽内容和实例详情校验，单一写事务处理扣料、发放与详情，提交后按已证顺序交付增量回执和权威槽位状态。自动验收应覆盖重复素材槽、模板与槽不符、非法材料、属性用值、失败零变动、保全回滚、重放及重登。

## 衣柜原生入口

**ClientStatic 文案 / Unknown 可达性。** 同版日文 `dstr.dat` 的 `51000–51006` 有衣柜、克隆装扮限制、移回装扮栏以及扩容文案。`60325–60327` 是另一个名为「タウの衣装室」的文案组，描述挂入装扮和按等级领奖。两组文案的入口和实际适用关系仍待证。

**同版参照枚举。** `ServerS4A21` 的候选为 `NOTI 0x0425/0x0426` 与 `CMD 0x043C/0x043D/0x0445`。A21 静态身份表在相应方向和族均无这些条目。现行 dev 和 upstream PVF 文件表按 `closet`、`wardrobe`、`dressroom` 搜索均无命中，`ui/inventory/inventory_avatar*.xui` 的控件 ID 只有装扮栏扩展的具名项。仍需找到现行入口、资源及可重复的发包路径，才能确定持久化与权限。现有[收集箱](../../CollectionBox-Implementation-20261019.md)已按自己的协议与资产语义交付。

## 2026-12-01 实机菜单

用户使用 `Client-56-Trace` 的 `Daphne56` 在暗黑城打开达芙妮菜单。截图 SHA-256 `AE1E1FD3C7208262820F1622D1231EE9FE526A1A6E4B03FFAE53F257322124E4`，显示「聊天」「商店」「分解时装」「徽章合成」「赠送」，当场确认找不到转换项。客户端 DNF.exe 哈希为 `1F8244D3…`，PVF 为 `A97132DD…`，对应隔离 Host `0.3.5+f654ad6f1`。本轮证据覆盖菜单可见性，转换请求和结算未执行。客户端配置为 `trace`，已生成诊断日志，但当前补丁组合未加载全帧 `NetworkHook` 插件，本次无全帧日志。

## 2026-12-01 隔离 PVF 转换窗口

`content:0.3.3-dev.1-lab56` 在 dev PVF 的 `npc/daphne.npc` 中增加 `[avatar conversion] 33`。客户端 `Client-56-Conversion` 与隔离 Host 使用相同 PVF，SHA-256 `1FAAC9EA6E54E557B4E81CDD18678E8B770E55B0787B14DB997FCB5898300E0D`。用户用 `Daphne56` 打开两页，截图归档于本工作树 `artifacts/a21-followup-56/enable-conversion/`。

| 页签目标 | 画面中的材料提示 | 截图与 SHA-256 |
| --- | --- | --- |
| 可交易稀有装扮 | 六个槽位，放入同一部位的高级装扮 | `six-item-tab.png` `6D3B798D305C0EFCB6B632423607319DFA7DE69F733BD429F49F9A15718CBD74` |
| 不可交易的克隆稀有装扮 | 一个槽位，放入稀有装扮 | `one-item-tab.png` `F5DC129AF7D39F1658D63134989CBFAB41148D24A3949A8113166B3C7DD10328` |

两张截图中材料槽均为空，转换按钮处于禁用状态。隔离 Host 未注册 `0x0320`，可从未处理帧日志读取到达的完整请求正文。转换结算需要另取同版服务端证据。

## 待实机步骤

1. 在隔离客户端用六件同职业同部位可交易高级装扮和一件稀有装扮分别测试。记录两页的属性选项、费用和徽章确认提示。先取消一次，核取消期间是否发送 `CMD 0x0320`，再重开确认，由隔离 Host 记录请求正文。两页的双向结算取证需要全帧日志。
2. 从能实际结算 `0x0320` 的同版环境取得两页的成功和服务端失败样本。若只有现有自建服和本轮核对的上游，成功样本仍缺来源。同步记录请求、同号应答、后续库存帧和前后资产。每页至少各测一件有效属性选择及一件有徽章或有染色的材料，核对扣除的币和道具、产物模板、所选属性、孔位、原徽章去向、染色与重登结果。
3. 记录错误职业、部位、品级、不可交易、锁定、限期和槽不足的拒绝位置。区分界面本地禁用与服务器回执，有失败回执时保留原因字节和资产快照，并核能否重试、重登后是否一致。
4. 独立检查当前装扮栏、克隆装扮相关窗口和城镇功能入口。衣柜若可打开，先录界面和原生请求，随后取存放、取回、扩容、重登的双向帧。无可达入口则记下已查窗口、客户端与 PVF 版本。

## 本轮自动验证

- 隔离构建 `Tool/PvfProbe/PvfProbe.csproj`，跨档案比较转换表 `15/15`、转换窗 UTF-16 文本一致。独立静态脚本核对登记镜像与转储的哈希和六处指令范围，断言模式正文长度、响应读序、失败分支、染色块消费点和衣柜候选身份的对照结果。
- `dotnet test Server/86JP.Server.slnx --filter 'Category=Unit' --disable-build-servers -m:3 -v quiet` 退出 `0`，报告 `2279` 项通过。另行运行主线 `AvatarCompoundTcpTests` 和 `AvatarDisjointTcpTests`，`2/2` 通过，覆盖既有合成及分解拒绝的 TCP 路径。测试用工作树内临时库和系统分配的空闲端口。
- `git diff --check` 和改动文档的 22 个本地链接及锚点检查通过。`check-server-documentation-sync.py` 对主线基线和本轮 catalog 均返回 `1`，完整输出相同，均有 `786` 条既有差异。首项涉及对账器只读取协议项目中的 `const`，而 `ClientMessageType` 已由 Data 项目的枚举定义。
- 工作树内记录在 `artifacts/a21-followup-56/`。本轮自动验证覆盖取证与主线回归。`0x0320` 真实结算及衣柜入口仍待实机取证。
