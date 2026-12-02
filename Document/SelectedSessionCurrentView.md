# 选角结果与运行期当前视图

`SelectCharacterResult` 是选角回复的一次性组包值，不是会话运行态。发布后，
会话进入世界只是在线身份（`OnlineStateRegistry`）上选中会话记录的阶段变化
（`ISelectedSessionDomainService.EnterWorld` / `IsInWorld`）；是否落库位置不存储，拆除时由频道的 `!IsTransient` 推导。
在线身份不保存角色、背包、任务、金币或装备耐久。

运行期需要较完整的角色投影时，调用 `ISelectedCharacterCurrentViewDomainService.TryLoadAsync`：

1. 用连接 ID、角色 ID 和代际确认这是当前已发布会话。
2. 通过独立的 `ICharacterCurrentStateQueryDomainService.ReadAsync`，从角色、物品、账号、
   任务、世界规则及运行期位置各自的主人重新读取并组装。在线查询不调用选角准备服务，
   不执行登录恢复、技能调整、物品清理或出生点计算。当前位置同时用于角色状态、
   世界位置投影及邻接状态查询；没有在线位置时明确报错，不使用登录落点代替。
3. 读取完成后再次检查精确会话，避免旧连接向 replacement connection 投影。

物品移动、修理及耐久消耗直接修改物品领域持久化状态。副本选择、进图、回城、
查看角色和外观通知都重新取当前物品；不会把登录时的旧耐久再灌回客户端。
不得增加入场物品副本、脏标记或退场整份回写链路。
当前库存投影由入场读取链路组装，物品修改通过引用、取出记录与生命周期服务完成；
见 [物品与容器](ItemContainers.md)。

位置、队伍血量百分比、物品冷却与灵药加成都经 `IOnlineCharacterRuntimeDomainService` 读写，
记录属于开始它的会话代数，其中位置与城镇区域成员是位置服务里的同一条记录；旧连接的迟到写入与清理不能改到或移除新连接的记录。
这些短期运行态不复制整份 `SelectCharacterResult`。

选角快照经 `IEntryPlacementRuleService.ResolveAsync` 取得登录落点。快照之后，出生点槽的
`SpawnPlacementEntryParticipant` 经 `ISelectCharacterSpawnDomainService.PlaceAtSpawnAsync` 将落点写入组包值，
在频道允许保留位置时写库。
普通频道的上次城镇不存在、没有到达门或门坐标无法编码时，回退到配置的初始城镇到达门。
初始城镇同样无有效到达门时仍报告配置错误；内容读取异常不被兜底吞掉。
受限频道继续使用自身指定区域的临时落点，避免跨到不允许的城镇。
会话发布后在线视图从位置 owner 读取当前记录。

在线查询只读运行期位置，不能因城镇缺登录到达门而中断选图。

完整人物刷新及人物外观重试快照还须从 `IDungeonParticipationDomainService` 读取当前副本参与关系，
由 `CharacterStateProjection.CompleteRuntimeIdentityProjection` 将公开身份的 `UserState` 投影为1。
无参与关系时保留资料值；投影不修改资料或持久化临时副本身份。换装、称号、到期装备、
转职任务和升级券等当前视图消费者复用此入口；城镇在场和选角各自保持原有边界。

自动构建、回归与实际 PVF 测试不替代 A21 实机验收；客户端选图、进图、组队及回城
表现需要在部署后分别验证。
