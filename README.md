# PortBook · v0.5.2

一款 Windows 本地资产管理器，集中记录服务器、SSH 登录资料、到期时间、网站账号、API 密钥和证书状态。首次打开是空账簿。没有内置服务器，也不会自动导入其他版本的账簿。

## 从这里开始

1. 在 Windows 11 x64 下配置 Windows Hello，然后运行 `PortBook.exe`。用这台电脑的 PIN、指纹或人脸解锁。
2. 点击 **添加服务器**，填写名称、IPv4 或域名、用户名和 SSH 端口。可以只建档，暂时留空私钥。没有固定到期日时请勾选对应选项。
3. 若要连接服务器，在 **编辑** 中选择私钥文件和主机信任文件。使用 Windows 自带的 OpenSSH 客户端，私钥旁边需有同名 `.pub` 文件。程序以非交互模式连接，不使用 SSH Agent。
4. 保存前通过服务商控制台等独立渠道核对主机指纹。当前支持在 `known_hosts` 中明文列出主机的 ED25519 条目。非标准端口格式如 `[host.example.com]:2222`。
5. 进入服务器详情中的 **配置服务与连接**。官网、备用连接和服务同步都可留空，各台服务器分别配置。

只想记账号或 API 密钥时，可直接进入对应分类点击 **新增**。登录验证结果由用户手动记录，检测网站可达性不会自动尝试账号密码。

## 查找和处理记录

- 按 **Ctrl + F** 搜索当前目录。多个关键词用空格分隔，例如 `开发 demo` 可以同时匹配服务器名称和登录账号。搜索不包含密码、API 密钥或备注。在搜索框按 **Esc** 清空文字。
- 顶部数字按当前分类、来源服务器和搜索词统计。点击数字筛选列表，再点一次取消该条件。「30 天内到期」包含今天和第 30 天。「待补密码」只统计需要密码且尚未录入的账号。
- 在服务器详情中点击「关联账号」或「关联证书」查看关联记录。点击「返回服务器」回到来源服务器。证书隐藏时不计入统计。
- 编辑现有记录后保留筛选条件。补完密码或更新日期后，已不符合条件的记录会退出当前列表。点击「清除筛选」可查看该分类的全部记录。

## 可选服务

| 功能 | 配置与范围 |
| --- | --- |
| 服务商入口 | 填写不含登录凭据、查询参数和片段的 HTTPS 地址。保存后使用「官网」跳转。 |
| Tailscale | 主地址优先。备用项可填 Tailscale IPv4 或同账号下唯一在线的设备名，沿用 SSH 端口和已核对的主机身份。 |
| Docker | 服务器需有 Python 3 和执行 `docker ps -a` 的权限。手动同步后按服务器和容器名区分记录。可按容器名或镜像短名排除，逗号分隔。 |
| 1Panel | 选填包含 `conf.d` 和 `sites` 的网站根目录。仅识别部分单站点 HTTPS 根路径反代，结合本机 TCP 映射匹配。无法确定时留空，保留手动填写的网址。 |
| CertD | 填写服务器可读的 SQLite 绝对路径，再点击「关联 CertD 证书」。适配目标是 CertD 1.48.0 的表结构，需 SQLite JSON 支持。仅查询状态，不负责续期或部署。 |
| 证书检测 | 仓库域名可填 `*.example.com`，HTTPS 检查填 `www.example.com` 这样的具体站点。也可以只勾选「显示网站证书」手动建档。任务计划按 CertD 时区显示，时间戳按电脑本地时间显示。 |

Docker 和 CertD 通过 SSH 将随程序打包的 Python 脚本送到服务器执行。前者读取列表及可选的网站配置，后者以只读模式查询指定的数据库。请按需授权，勿为了试用给普通账号扩大权限。未覆盖自定义网络、复杂的反向代理配置或其他 CertD 存储后端。

## 本地数据与换机

- 数据目录为 `%LOCALAPPDATA%\PortBook\Community`。账簿 `assets.dat` 及上一版 `.previous` 由当前 Windows 用户的 DPAPI 保护，证书显示偏好单独保存。Windows Hello 控制应用启动。同一用户权限下运行的其他程序仍可能访问这些数据。
- 请保管原始凭据和恢复资料。把账簿文件复制到另一台电脑不能直接解锁。剪贴板、导出的日历和配对文件也可能含有个人信息。
- 在 **让新电脑连服务器** 中按当前电脑的角色操作。用可信渠道在自己的两台电脑间传递申请和授权文件，分别核对公钥指纹与文件核对码。单台服务器详情中的入口只允许选中该服务器。
- 新电脑生成的 SSH 私钥位于 `%USERPROFILE%\.ssh\portbook_community_ed25519`，没有额外口令。私钥留在本机。批准会将新公钥写入所选服务器账号的 `authorized_keys`，需要在服务器端撤销授权。此流程不会同步网站密码或 API 密钥。

### 两台电脑之间的操作顺序

| 在哪台电脑上 | 需要做什么 | 接下来 |
| --- | --- | --- |
| 想要访问服务器的新电脑 | 选择「这是新电脑，我要申请访问」，保存申请文件 | 把 `.pbreq` 带到原电脑，保留指纹页面 |
| 已经能登录服务器的原电脑 | 打开申请，核对指纹，勾选允许访问的账号，选定保存位置并完成确认和 Windows Hello 验证 | 将 `.pbgrant` 带回新电脑，保留核对码 |
| 发出申请的新电脑 | 在原来的 Windows 账户中导入授权文件，核对两边的核对码 | 打开 SSH 或复制 SSH 命令给本机 AI 助手 |

## 从源码构建

在装有 .NET Framework 4.8、Windows SDK 10 或以上及 Python 3 的 Windows x64 开发机上，从项目根目录运行 PowerShell。正常构建只生成桌面程序，不需要在用户电脑安装 Python。

```powershell
.\build.ps1
.\build.ps1 -SelfTest
python -B tests/test_adapters.py
$p = Start-Process .\dist\Tests.exe -Wait -PassThru
if ($p.ExitCode -ne 0) { throw 'Desktop tests failed' }
Get-Content .\dist\checks.txt
python -B scripts/check_release.py --binary
```

应用位于 `dist\PortBook.exe`，当前为未签名的验收版本。测试使用临时账簿、虚构站点和模拟数据库，静态预览输出到 `dist`，不会替代真实 Windows Hello、SSH 或在线服务的端到端验证。

## 版本提交

每个版本更新显示版本、程序集、清单与变更记录。从干净的源码目录构建，先检查源码和程序，再逐项暂存，复查 Git 索引。

```powershell
python -B scripts/check_release.py --binary
git add -- .gitignore .gitattributes README.md CHANGELOG.md build.ps1 src tests scripts
git diff --cached --check
python -B scripts/check_release.py --staged --binary
git diff --cached
```

逐步确认通过后再提交，创建对应的 `v主版本.次版本.修订号` 附注标签，核对目标仓库与可见性，将主分支和该标签一起推送至 GitHub。检查脚本使用文件白名单和常见敏感信息模式，无法识别所有自定义域名、用户名或凭据。发布前还需人工复核并在本机比对个人标识，切勿将比对清单写进仓库。
