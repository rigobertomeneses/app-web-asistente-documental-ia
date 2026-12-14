"""PreToolUse guard for Claude Code.

Reads the hook payload (JSON) from stdin and answers with a permission decision when a tool call is risky:

  deny  - never reasonable without a human: force-push to a protected branch, staging secrets, reading .env files,
          `rm -rf` outside the project, `sqlcmd` or a connection string aimed at a database outside this project.
  ask   - legitimate but irreversible or outward-facing: deploys, publishing packages, destructive database commands,
          force-with-lease pushes, `git add --force`, an evaluation run against the paid model.

Anything else passes silently (exit 0, no output). If the guard itself fails, it also passes: a bug in the guard must
never block normal work. Tests: `python -m unittest discover -s .claude/hooks/tests`.
"""
import json
import os
import re
import shlex
import sys

PROTECTED_BRANCHES = ('main', 'master', 'production', 'release')
SECRET_FILE = re.compile(r'(^|[\\/])(\.env(\.(?!example$|sample$|template$)[\w.-]+)?|[\w.-]*\.(pem|key|p12|pfx|keystore|jks)|'
                         r'id_(rsa|ed25519)|credentials(\.json)?|secrets?\.(json|ya?ml))$', re.I)
ASK_COMMANDS = [
    (re.compile(r'\b(npm|pnpm|yarn)\s+publish\b|\bdotnet\s+nuget\s+push\b'), 'package publish'),
    (re.compile(r'\bdotnet\s+ef\s+database\s+(drop|update\s+0)\b'), 'destructive migration'),
    (re.compile(r'\bdrop\s+(database|table)\b|\btruncate\s+table\b', re.I), 'destructive SQL'),
    (re.compile(r'src[\\/]Eval\b.*--provider\s+claude', re.I), 'paid evaluation run (it calls the model and costs money)'),
    (re.compile(r'\bgh\s+repo\s+(delete|edit\b.*--visibility)'), 'repository visibility or deletion'),
]
# Only databases named asistente_documental* belong to this project (ADR 0007).
FOREIGN_DATABASE = re.compile(r'(?:-d\s+|database\s*=\s*|\buse\s+\[?)(?!asistente_documental)([A-Za-z_][\w.-]*)', re.I)


def decide(decision, reason):
    print(json.dumps({'hookSpecificOutput': {'hookEventName': 'PreToolUse',
                                             'permissionDecision': decision,
                                             'permissionDecisionReason': reason}}))
    sys.exit(0)


def split(command):
    try:
        return shlex.split(command, posix=True)
    except ValueError:
        return command.split()


def segments(command):
    """Split a shell line on &&, ||, ; and | so each sub-command is checked on its own."""
    return [s.strip() for s in re.split(r'&&|\|\||;|\|', command) if s.strip()]


def inside(path, root):
    path, root = os.path.normcase(os.path.abspath(path)), os.path.normcase(os.path.abspath(root))
    return path == root or path.startswith(root + os.sep)


def check_git_push(args):
    if 'push' not in args:
        return
    rest = args[args.index('push') + 1:]
    force = any(a in ('-f', '--force') or a.startswith('--force=') or (a.startswith('+') and len(a) > 1) for a in rest)
    lease = any(a.startswith('--force-with-lease') for a in rest)
    targets = [a.lstrip('+').split(':')[-1] for a in rest if not a.startswith('-')][1:]
    protected = any(t in PROTECTED_BRANCHES for t in targets) or not targets
    if force and protected:
        decide('deny', 'Force-push to a protected branch rewrites shared history. Open a pull request instead.')
    if lease or force:
        decide('ask', 'Force-push rewrites remote history. Confirm the branch and that nobody else uses it.')


def check_git_add(args):
    if 'add' not in args:
        return
    rest = args[args.index('add') + 1:]
    files = [a for a in rest if not a.startswith('-')]
    if any(SECRET_FILE.search(f) for f in files):
        decide('deny', 'That file looks like a secret (.env, key or credentials). Keep it out of Git.')
    if '-f' in rest or '--force' in rest:
        decide('ask', '`git add --force` stages a file that .gitignore excludes on purpose. Confirm it is not a secret.')


def check_rm(args, cwd):
    if not args or args[0] != 'rm':
        return
    flags = ''.join(a[1:] for a in args[1:] if a.startswith('-') and not a.startswith('--'))
    if 'r' not in flags.lower() and '--recursive' not in args:
        return
    for target in (a for a in args[1:] if not a.startswith('-')):
        expanded = os.path.expanduser(target)
        if target in ('/', '~', '*', '.', '..') or not inside(os.path.join(cwd, expanded), cwd):
            decide('deny', f'Recursive delete of "{target}" reaches outside the project.')


def check_bash(command, cwd):
    for part in segments(command):
        args = split(part)
        if not args:
            continue
        if args[0] == 'git':
            check_git_push(args)
            check_git_add(args)
        check_rm(args, cwd)
        if args[0] in ('cat', 'less', 'more', 'head', 'tail', 'type', 'Get-Content') and \
                any(SECRET_FILE.search(a) for a in args[1:]):
            decide('deny', 'Reading a secrets file prints credentials into the session log.')
    if re.search(r'\bsqlcmd\b|ConnectionStrings__Default', command, re.I):
        match = FOREIGN_DATABASE.search(command)
        if match and match.group(1).lower() not in ('master',):
            decide('deny', f'Database "{match.group(1)}" is not one of this project\'s (asistente_documental*). Leave it alone.')
    for pattern, label in ASK_COMMANDS:
        if pattern.search(command):
            decide('ask', f'This looks like a {label}. It is irreversible or outward-facing: confirm before running.')


def main():
    payload = json.load(sys.stdin)
    tool = payload.get('tool_name', '')
    data = payload.get('tool_input', {}) or {}
    cwd = payload.get('cwd') or os.getcwd()
    if tool in ('Bash', 'PowerShell'):
        check_bash(data.get('command', ''), cwd)
    elif tool in ('Read', 'Edit', 'Write'):
        path = data.get('file_path', '')
        if SECRET_FILE.search(path.replace('\\', '/')):
            decide('deny', 'Secrets files stay out of the conversation. Use .env.example for the shape.')


if __name__ == '__main__':
    try:
        main()
    except SystemExit:
        raise
    except Exception:  # fail open: a broken guard never blocks work
        sys.exit(0)
