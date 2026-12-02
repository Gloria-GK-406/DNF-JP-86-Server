# TASK-01 在线用户进程级代次

## 工作契约

- 修订：1
- 结果：完成 T-000、RQ-007 的直接离开验证。不同连接实例在复用 ID 后仍产生不同精确身份。
- 范围：在线状态注册表的分配、直接离开回归及依赖在线代次数值的测试断言。
- 验证：回归先验证身份区分，再验证持久坐标和新会话选中身份、活动及运行态。运行本项及直接关联的既有测试。
- 结果复审：required。后续幽灵作业依赖该身份，对代次迁移的漏改会把离开指向后继会话。

## 实施细节

1. 用不同连接对象验证复用 ID 的选中身份区分。测试在调用旧身份离开前先断言身份已区分，再独立读取 SQLite，并检查当前世界状态。
2. 将初建、首次认证和推进统一为线程安全、受溢出检查的进程级分配；认证仍保持重试同账号的幂等性。
3. 将绑定实际在线代次的测试改为身份匹配或推进语义。幽灵 CMD 入口的同一保护在启用作业的工作单元核对。

## 结果

- 状态：done
- `OnlineStateRegistry` 新建、认证和世界状态推进走同一个进程级分配；数值跨在线用户与注册表实例单调，精确身份字段和构造签名沿用原定义。
- `OnlineUserServiceTests` 的注册快照验证正值，认证验证代次区分；`OnlineIdentityTests` 的入场与释放验证代次区分；`OtherCharacterDetailQueryDomainServiceTests` 验证投影持有后继精确目标。
- 先跑 Release 下 `GhostIdentityIsolationTests`，失败在不同物理连接的选中身份相等，离开调用未执行。修改后以该类及 `OnlineIdentityTests`、`OnlineUserServiceTests`、`OtherCharacterDetailQueryDomainServiceTests` 为过滤范围重跑，18 项通过。真实离开后独立核对 SQLite 位置、选中身份、活动及运行态。
- 快审发现受检查的代次分配必须发生在认证参与者准备阶段，避免其提交阶段出现溢出异常。已改为准备时预留、提交时经原精确校验发布；新鲜 Release 回归含 GameLogin，共 46 项通过。独立复审 approved。
