import json
import os
import subprocess
import sys
import unittest

GUARD = os.path.join(os.path.dirname(__file__), '..', 'guard.py')


def run(tool, **tool_input):
    payload = json.dumps({'tool_name': tool, 'tool_input': tool_input, 'cwd': os.getcwd()})
    out = subprocess.run([sys.executable, GUARD], input=payload, capture_output=True, text=True, check=True).stdout
    return json.loads(out)['hookSpecificOutput']['permissionDecision'] if out.strip() else 'allow'


class GuardTests(unittest.TestCase):
    def test_force_push_to_main_is_denied(self):
        self.assertEqual(run('Bash', command='git push --force origin main'), 'deny')

    def test_plain_push_passes_to_the_permission_settings(self):
        self.assertEqual(run('Bash', command='git push origin main'), 'allow')

    def test_reading_a_secrets_file_is_denied(self):
        self.assertEqual(run('Read', file_path='api/src/Api/secrets.json'), 'deny')

    def test_foreign_database_is_denied(self):
        self.assertEqual(run('Bash', command='sqlcmd -S localhost -E -d other_app -Q "SELECT 1"'), 'deny')

    def test_project_database_is_allowed(self):
        self.assertEqual(run('Bash', command='sqlcmd -S localhost -E -d asistente_documental -Q "SELECT 1"'), 'allow')

    def test_paid_evaluation_asks(self):
        self.assertEqual(run('Bash', command='dotnet run --project src/Eval -- --provider claude --max-cost-usd 5'), 'ask')

    def test_fake_evaluation_is_allowed(self):
        self.assertEqual(run('Bash', command='dotnet run --project src/Eval -- --provider fake'), 'allow')

    def test_drop_database_asks(self):
        self.assertEqual(run('Bash', command='sqlcmd -S localhost -E -Q "DROP DATABASE asistente_documental_test"'), 'ask')


if __name__ == '__main__':
    unittest.main()
