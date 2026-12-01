---
name: unity-standards
description: kiva 项目的 Unity 6 / C# 代码规范。写、改、审查、重构 Unity 代码时使用——MonoBehaviour、ScriptableObject、资源加载、URP 渲染、asmdef、Edit/Play Mode 测试、性能与内存热点、命名与目录结构。
---

# Unity 规范（kiva）

规则原文收在 `references/`（来自 deft directive，MIT）。本文件是「怎么用」和「本项目怎么落地」；规范原文不要改，有冲突就写进这里。

## 先读哪份

按任务挑，别一次读五份：

| 任务 | 读 |
|---|---|
| 改任何 C# | `references/csharp.md`（通用 C# 规则，Unity 代码全部适用） |
| 碰 MonoBehaviour / SO / 资源加载 / 渲染 / asmdef | `references/unity.md` |
| 写测试 | `references/unity.md` 的 Testing + Coverage 节，再看 `references/testing.md` |
| 查规则出处、移植到别的项目 | `references/framework-*.md`（只有框架背景，**不**覆盖本项目工作流） |

## 优先级

1. 用户这次的具体要求
2. `CLAUDE.md`、`docs/代码规范.md` —— 本项目已有约定（目录、程序集、场景与界面栈、PauseService、输入表等）
3. `references/unity.md` 与 `references/csharp.md`
4. `references/testing.md` 的通用条款

`unity.md` 自己声明是「Unity 专属覆盖与补充」，所以它和 `testing.md` 冲突时以它为准。两份都和本项目现状冲突时，以现状为准，并把差异记到本文件。

## 本项目实况（别照抄规范里的假设）

- Unity **6000.6.10f1**，URP **17.6.0**，Input System **1.20.1**，uGUI，Test Framework **1.8**。
- 资源加载用 Addressables **2.11.2**，不用 `Resources/`。没有 HDRP、没有 VContainer、没有 ECS/DOTS，规范里提到它们的地方是「以后要做时该怎么做」。
- 程序集已就位：`Kiva.Runtime`、`Kiva.EditorTools`、`Kiva.Tests.EditMode`、`Kiva.Tests.PlayMode`。新脚本放进这四个里对应的那个，不要为功能新建运行时程序集。
- 代码按地址加载的资源放 `Assets/Content/`（仓库）或 `Assets/LocalAssets/Content/`（本地角色包），地址是去掉扩展名的相对路径，分组和标签由 `Kiva.EditorTools.ContentAddresses` 自动同步。启动资源（标签 `core`）走 `GameAssets`，其余走带持有者的 `AssetScope`，异步加载、同步读取、`Dispose` 释放。细则见 `docs/代码规范.md` 的「资源加载」。能靠 Inspector 引用的就别按地址加载。
- 覆盖率：`unity.md` 要求运行时逻辑程序集 **≥75%**，`testing.md` 要求 **≥85%**。本项目以 75% 为运行时底线。
- 规范里的 `task check` / `task test:coverage` 在本项目不存在。门禁是：跑 EditMode/PlayMode 测试 + `dotnet format whitespace --folder .`。

## 写的时候盯这几条

列的都是这个项目里最容易犯的：

**帆布与生命周期**
- `⊗` `Update`/`FixedUpdate` 里 `GetComponent`、`Camera.main`、字符串拼接、LINQ、每次 new 集合 —— 在 `Awake`/`OnEnable` 缓存
- `⊗` 空的 `Update`/`Start`/`LateUpdate` —— 空着也有调用开销，没内容就删掉
- `~` `Awake` 里依赖别的对象（顺序没人保证）→ `Start` 或惰性初始化
- `⊗` `SendMessage` / `BroadcastMessage` / 字符串版 `Invoke`
- `⊗` `async void` —— 用 `async Awaitable`（Unity 6 自带、池化、跟 Player Loop 走）或协程
- `~` 协程里缓存 `WaitForSeconds`

**Unity 的坑**
- `⊗` 对 `UnityEngine.Object` 用 `is null` / `ReferenceEquals` —— 用 `== null`，假 null 只有它认
- `⊗` 运行时 `DestroyImmediate` —— 用 `Destroy`
- `⊗` 运行时 `GameObject.Find` / `FindObjectOfType` 走热路径
- `⊗` `gameObject.tag == "X"` —— 用 `CompareTag`
- `⊗` 运行时 finalizer
- `~` 编辑器专用代码用 `#if UNITY_EDITOR` 且放进 `Kiva.EditorTools`

**数据与通信**
- `!` Inspector 字段一律 `[SerializeField] private`，配 `[Header]` / `[Tooltip]`
- `~` 共享配置、设计可调参数、系统间事件用 ScriptableObject（事件用 SO Event 解耦）
- `≉` SO 里存可变的 per-instance 运行时状态 —— SO 是共享资源
- `≉` 单例当主架构 —— 用 SO 或注入
- `!` 高频生成销毁的对象走 `ObjectPool<T>`
- `≉` 用字符串做标识 —— 枚举、SO 引用、tag

**规模**
- `≉` 超过 300 行的 God MonoBehaviour —— 拆
- `≉` 深的 MonoBehaviour 继承 —— 组合 + 接口

## 命名与结构速查

- 类型、方法、属性、事件 `PascalCase`；参数与局部 `camelCase`；私有字段 `_camelCase`
- 接口 `I` 前缀；异步方法 `Async` 后缀
- 一个文件一个公开类型，文件名 = 类型名；命名空间跟文件夹（`Kiva.Core`、`Kiva.Workshop`……）
- 成员顺序：字段 → 属性 → 事件 → Unity 生命周期 → 公开方法 → 私有方法
- `⊗` 匈牙利命名 / 类型前缀

## 收尾自查

按顺序过一遍，不全过就别报完成：

1. 新脚本在正确的目录和程序集里，`using` 没有跨层
2. 热路径没有新增分配；没有 `Update` 里的 `GetComponent`；没有空的生命周期方法
3. 新逻辑有测试：纯逻辑进 `Tests/EditMode`（`[Test]`），要帧/时间/场景的进 `Tests/PlayMode`（`[UnityTest]`）；日志断言前先 `LogAssert.Expect`
4. 资源移动或改名时 `.meta` 一起走
5. 格式化单独一次提交，不和功能改动混在一起

## 出处

- 原文仓库：[deftai/directive](https://github.com/deftai/directive) @ `b33dc8ef97afb989850a5f98cf7f67b0b7835376`
- 收录文件：`platforms/unity.md`、`languages/csharp.md`、`coding/testing.md`，以及它引用的 `main.md`、`PROJECT.md`（后两份只作背景）
- 许可：MIT，Copyright (c) 2025-2026 Jonathan "visionik" Taylor，全文见 `references/LICENSE.md`
