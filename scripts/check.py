"""Runs every check of the repository in one command: API build, format and tests, the guard hook's tests, then the
panel's lint, types, tests and build. Exit code 0 only if all of them pass.

The API tests need SQL Server: they create and migrate the database named by ASISTENTE_TEST_DB (default
`asistente_documental_test` on localhost) and refuse any name outside the `asistente_documental` prefix.

Usage: python scripts/check.py [--api-only | --web-only]
"""
import os
import subprocess
import sys
import time

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
NPM = 'npm.cmd' if os.name == 'nt' else 'npm'

STEPS = {
    'api': [
        ('api: build', ['dotnet', 'build', 'Asistente.slnx', '-warnaserror'], 'api'),
        ('api: format', ['dotnet', 'format', 'Asistente.slnx', '--verify-no-changes'], 'api'),
        ('api: tests', ['dotnet', 'test', '--solution', 'Asistente.slnx', '--no-build'], 'api'),
    ],
    'hook': [
        ('hook: tests', [sys.executable, '-m', 'unittest', 'discover', '-s', '.claude/hooks/tests', '-q'], '.'),
    ],
    'web': [
        ('web: install', [NPM, 'ci', '--no-audit', '--no-fund'], 'web'),
        ('web: lint, types, tests, build', [NPM, 'run', 'check'], 'web'),
    ],
}


def main(argv):
    parts = ['api'] if '--api-only' in argv else ['web'] if '--web-only' in argv else ['api', 'hook', 'web']
    results = []
    for part in parts:
        for name, command, folder in STEPS[part]:
            print(f'\n== {name}: {" ".join(command)}', flush=True)
            started = time.monotonic()
            code = subprocess.call(command, cwd=os.path.join(ROOT, folder))
            results.append((name, code, time.monotonic() - started))
            if code != 0 and name.endswith('build'):
                break  # nothing after a failed build means anything
    print('\n== summary')
    for name, code, seconds in results:
        print(f'{"ok  " if code == 0 else "FAIL"} {name} ({seconds:.0f} s)')
    return 0 if all(code == 0 for _, code, _ in results) else 1


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
