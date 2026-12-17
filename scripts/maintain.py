"""ReleaseDesk maintenance. Run from any directory with Python 3.11+ on Windows."""
import argparse
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import time
import xml.etree.ElementTree as ET

from portable import (ROOT, APP, assets_for, backup, digest,
                      idle_install, install_path, require, upgrade, verify_assets, version_number)

SCRIPTS = ROOT / 'scripts'
WORK = ROOT / 'artifacts' / 'maintenance'
TOOLS = ROOT.parent / 'ReleaseDesk'
REPO = 'sadinrain/ReleaseDesk'
VERSION = ET.parse(ROOT / 'src/ReleaseDesk.csproj').findtext('PropertyGroup/Version')
SUITES = ('engines', 'api', 'portable', 'locations', 'index', 'settings', 'workspace')


def run(*args, timeout=600, env=None, log_prefix=None):
    result = subprocess.run(args, cwd=ROOT, timeout=timeout, env=env, stdin=subprocess.DEVNULL,
                            capture_output=True, encoding='utf-8', errors='replace')
    if log_prefix:
        for line in result.stdout.splitlines():
            if line.startswith(log_prefix):
                print(line, flush=True)
    if result.returncode:
        tail = '\n'.join((result.stdout + '\n' + result.stderr).splitlines()[-10:])
        raise RuntimeError(f'{Path(args[0]).name} 退出码 {result.returncode}\n{tail}')
    return result.stdout.strip()


def setup_sdk():
    version = json.loads((ROOT / 'global.json').read_text(encoding='utf-8-sig'))['sdk']['version']
    local = TOOLS / '.sdk'
    if (local / 'sdk' / version).is_dir() and (local / 'dotnet.exe').is_file():
        os.environ.update(DOTNET_ROOT=str(local), DOTNET_CLI_HOME=str(TOOLS / '.home'),
                          NUGET_PACKAGES=str(TOOLS / '.packages'), PATH=str(local) + os.pathsep + os.environ['PATH'])
    os.environ['DOTNET_NOLOGO'] = '1'
    require(run('dotnet', '--version') == version, '需要 global.json 指定的 SDK ' + version)


def build(source, output, *extra):
    setup_sdk()
    run('dotnet', 'restore', str(source), '--locked-mode')
    run('dotnet', 'build', str(source), '-c', 'Release', '--no-restore', '-o', str(output), *extra)


def package():
    setup_sdk()
    print(f'构建便携包 v{VERSION}', flush=True)
    run('pwsh', '-NoProfile', '-NonInteractive', '-File', str(SCRIPTS / 'package.ps1'),
        '-Tag', 'v' + VERSION, '-Dotnet', shutil.which('dotnet'), '-Local', log_prefix='aria2:')
    return ROOT / 'dist' / 'local'


def tests(app, suites):
    require((app / APP).is_file() and not (app / 'Data').exists(), '只允许在隔离目录中测试')
    report = app / 'test.txt'
    startup = subprocess.STARTUPINFO()
    startup.dwFlags |= subprocess.STARTF_USESHOWWINDOW
    startup.wShowWindow = subprocess.SW_HIDE
    for suite in suites:
        report.unlink(missing_ok=True)
        result = subprocess.run([app / APP, '--test-' + suite], cwd=app, timeout=180, startupinfo=startup,
                                creationflags=subprocess.CREATE_NO_WINDOW)
        lines = report.read_text(encoding='utf-8-sig').splitlines() if report.exists() else []
        if result.returncode or not lines or lines[0] != 'OK':
            raise RuntimeError(f'{suite} 测试失败，退出码 {result.returncode}\n' + '\n'.join(lines[:8]))
        print(f'通过 {suite}', flush=True)


def check():
    run(sys.executable, str(SCRIPTS / 'test_maintenance.py'))
    print('维护脚本自检通过', flush=True)
    dist = package()
    with tempfile.TemporaryDirectory(dir=WORK, prefix='qa-') as tmp:
        app = Path(tmp)
        verify_assets(dist, VERSION, signed=False, extract=app)
        tests(app, SUITES)
    print('本地完整验证通过，未发布。')


def quick_test(suites):
    app = WORK / 'debug'
    build(ROOT / 'src', app)
    if set(suites) & {'settings', 'engines'}:
        run(sys.executable, str(SCRIPTS / 'aria2.py'), str(app))
    tests(app, suites)


def audit(base, online, details):
    # Reuse the app's locked dependencies and matching code without changing its project or entry point.
    with tempfile.TemporaryDirectory(dir=WORK, prefix='audit-') as tmp:
        scratch = Path(tmp)
        src, out = scratch / 'src', scratch / 'out'
        src.mkdir()
        for path in (ROOT / 'src').iterdir():
            if path.is_file() and path.suffix in {'.cs', '.csproj', '.json', '.ico', '.png', '.txt', '.xaml'}:
                shutil.copyfile(path, src / path.name)
        shutil.copyfile(SCRIPTS / 'Audit.cs', src / 'Audit.cs')
        build(src, out, '-p:StartupObject=MaintenanceAudit', '-p:OutputType=Exe')
        cmd = [out / APP, scratch / 'empty', base, str(online)]
        if details:
            cmd.append('--details')
        result = subprocess.run(cmd, cwd=out, timeout=1800, creationflags=subprocess.CREATE_NO_WINDOW,
                                capture_output=True, encoding='utf-8', errors='replace')
        print(result.stdout.strip())
        if result.stderr:
            print(result.stderr.strip(), file=sys.stderr)
        return result.returncode


def gh(*args, timeout=120):
    binary = shutil.which('gh') or TOOLS / 'PublishTools/gh.exe'
    return run(binary, *args, timeout=timeout)


def fetch(tag, wait=0, commit=None):
    """Download into a fresh ignored directory. A partial release is never a verified cache."""
    version = tag[1:]
    expected = assets_for(version)
    deadline = time.monotonic() + wait
    while True:
        try:
            meta = json.loads(gh('api', f'repos/{REPO}/releases/tags/{tag}'))
            if not meta['draft']:
                break
        except RuntimeError as ex:
            if '404' not in str(ex) or not wait:
                raise
        if commit:
            runs = json.loads(gh('api', f'repos/{REPO}/actions/workflows/windows.yml/runs?event=push&head_sha={commit}'))
            for job in runs['workflow_runs']:
                if job['head_branch'] == tag and job['status'] == 'completed' and job['conclusion'] != 'success':
                    raise RuntimeError('标签工作流未通过 ' + job['html_url'])
        if time.monotonic() >= deadline:
            raise TimeoutError(f'等待 {tag} 超时。请检查 Actions，成功后使用 fetch，勿重复推送。')
        time.sleep(45)
    require(meta['tag_name'] == tag and not meta['prerelease'], '不是指定的正式版本')
    files = {a['name']: a['digest'] for a in meta['assets']}
    require(set(files) == expected and len(meta['assets']) == 4, '发布资产列表异常')
    target = WORK / 'releases' / tag
    if not target.exists():
        target.parent.mkdir(parents=True, exist_ok=True)
        with tempfile.TemporaryDirectory(dir=target.parent) as tmp:
            bundle = Path(tmp) / 'assets'
            bundle.mkdir()
            gh('release', 'download', tag, '--repo', REPO, '--dir', str(bundle), timeout=600)
            verify_public(bundle, version, files)
            bundle.rename(target)
    else:
        verify_public(target, version, files)
    print(f'正式版已核验 {meta["html_url"]}\n{target}')


def verify_public(folder, version, files):
    for name, expected in files.items():
        require('sha256:' + digest(folder / name) == expected, 'GitHub 资产摘要不匹配 ' + name)
    verify_assets(folder, version)


def git(*args):
    return run('git', *args)


def preflight(tag):
    require(git('branch', '--show-current') == 'main', '发布仅使用 main 分支')
    require(not git('status', '--porcelain'), '请先审核并提交本次改动，脚本不会自动添加文件')
    require(tag == 'v' + VERSION, '标签与项目版本不一致')
    origin = git('remote', 'get-url', '--push', '--all', 'origin')
    require(origin.removesuffix('.git') in {f'https://github.com/{REPO}', f'git@github.com:{REPO}'},
            '请核对 origin 推送地址')
    require(not git('tag', '--list', tag), '本地标签已存在，不能重复发布')
    prior = git('tag', '--list', 'v*', '--sort=-v:refname').splitlines()
    for old in prior:
        if old[1:].replace('.', '').isdigit() and old.count('.') == 2:
            require(version_number(VERSION) > version_number(old[1:]), '版本号必须高于已有正式标签')
            break
    require((ROOT / 'docs' / (tag + '.md')).is_file(), '缺少对应版本说明')
    return git('rev-parse', 'HEAD')


def publish(tag, apply):
    if not apply:
        print(f'预演 {REPO}  main + {tag}，将完整测试、原子推送、等待 Actions 并验证资产。')
        print('当前提交', preflight(tag))
        return
    commit = preflight(tag)
    gh('api', 'user', '--jq', '.login')
    # This repository uses GitHub CLI for authentication, including portable installations.
    helper = TOOLS / 'PublishTools'
    if not shutil.which('gh') and (helper / 'gh.exe').is_file():
        os.environ['PATH'] = str(helper) + os.pathsep + os.environ['PATH']
    os.environ['GIT_TERMINAL_PROMPT'] = '0'
    auth = ('-c', 'credential.helper=', '-c', 'credential.helper=!gh auth git-credential')
    ref = 'refs/tags/' + tag
    require(not git(*auth, 'ls-remote', '--refs', 'origin', ref), '远程标签已存在，不能重复发布')
    check()
    require(preflight(tag) == commit, '测试后源码发生了变化，停止推送')
    git(*auth, 'push', '--atomic', 'origin', commit + ':refs/heads/main', commit + ':' + ref)
    print(f'已推送 {commit[:10]} 和 {tag}，等待 Actions 发布。', flush=True)
    git('tag', tag, commit)
    fetch(tag, wait=1200, commit=commit)


def arguments():
    parser = argparse.ArgumentParser(description=__doc__)
    subs = parser.add_subparsers(dest='action')
    for name in ('status', 'build', 'package', 'check'):
        subs.add_parser(name)
    subs.add_parser('test').add_argument('suites', choices=SUITES, nargs='+')
    for name in ('publish', 'fetch', 'verify', 'upgrade', 'backup', 'audit'):
        sub = subs.add_parser(name)
        if name in ('publish', 'fetch', 'verify', 'upgrade'):
            sub.add_argument('tag', help='vX.Y.Z')
        if name in ('verify', 'upgrade'):
            sub.add_argument('--assets', type=Path, help='含四项正式资产的目录')
        if name in ('backup', 'audit', 'upgrade'):
            sub.add_argument('--install', type=Path, required=True, help='原程序所在目录')
        if name in ('publish', 'upgrade'):
            sub.add_argument('--apply', action='store_true', help='实际执行；默认仅预演')
        if name == 'audit':
            sub.add_argument('--online', type=int, choices=[1, 2], default=0, help='附加联网核对轮数')
            sub.add_argument('--details', action='store_true', help='显示未命中项及重复文件路径')
    return parser.parse_args()


def main():
    args = arguments()
    action = args.action or 'status'
    version_number(VERSION)
    if action == 'status':
        print(f'ReleaseDesk v{VERSION}  ' + git('log', '-1', '--format=%h %s'))
        print(git('status', '--short', '--branch'))
        return 0
    if hasattr(args, 'tag'):
        require(args.tag.startswith('v'), '使用 vX.Y.Z 标签')
        version_number(args.tag[1:])
    if hasattr(args, 'install'):
        base = install_path(args.install)
    if hasattr(args, 'assets'):
        assets = args.assets.resolve() if args.assets else WORK / 'releases' / args.tag
    WORK.mkdir(parents=True, exist_ok=True)
    if action == 'build':
        build(ROOT / 'src', WORK / 'debug')
        print('编译通过')
    elif action == 'test':
        quick_test(args.suites)
    elif action == 'package':
        dist = package()
        verify_assets(dist, VERSION, signed=False)
        print(dist / f'ReleaseDesk-{VERSION}-win-x64.zip')
    elif action == 'check':
        check()
    elif action == 'publish':
        publish(args.tag, args.apply)
    elif action == 'fetch':
        fetch(args.tag)
    elif action == 'verify':
        verify_assets(assets, args.tag[1:])
        print(f'{args.tag} 正式包摘要、签名、EXE、引擎与源码检查通过。')
    elif action == 'backup':
        with idle_install(base):
            backup(base)
    elif action == 'audit':
        return audit(base, args.online, args.details)
    elif action == 'upgrade':
        upgrade(base, assets, args.tag[1:], args.apply)
    return 0


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8')
    sys.stderr.reconfigure(encoding='utf-8')
    try:
        sys.exit(main())
    except Exception as exc:
        print(f'失败 · {exc}', file=sys.stderr)
        sys.exit(1)
