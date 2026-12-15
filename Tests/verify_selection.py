"""Exercise the desktop batch route with no-op module fixtures, never host tweaks."""
import os
from pathlib import Path
import subprocess
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[1]
SOURCE = (ROOT / 'winpulse.bat').read_text(encoding='utf-8-sig')
BLOCKS = (ROOT / 'lib/blocks.cmd').read_text(encoding='utf-8-sig')


def label_body(source, label, next_label):
    return source[source.index('\n:' + label + '\n') + 1:source.index('\n:' + next_label + '\n')]


@unittest.skipUnless(os.name == 'nt', 'Windows cmd.exe required')
class SelectionTransport(unittest.TestCase):
    def run_route(self, selected, visual='MotionOnly', dry='1', confirm='0', stop='0'):
        with tempfile.TemporaryDirectory(prefix='WinPulse-selection-') as folder:
            root = Path(folder)
            blocks = '@echo off\nset "entry=%~1"\nshift\ngoto %entry%\n'
            blocks += label_body(BLOCKS, 'BLOCKS_NORM', 'BLOCKS_CLEAR')
            blocks += label_body(BLOCKS, 'BLOCKS_CLEAR', 'BLOCKS_FLIP')
            blocks += '\n:BLOCKS_VERDICT_ALL\nexit /b 0\n:BLOCKS_CONFLICT\nif "!SEL_44!!SEL_53!"=="11" exit /b 1\nexit /b 0\n'
            blocks += ':BLOCKS_SELSTAT\nset "BS_N=0"\nfor /l %%n in (1,1,69) do (\nset "key=0%%n"\nfor %%v in (!key:~-2!) do if "!SEL_%%v!"=="1" set /a BS_N+=1\n)\nexit /b 0\n'
            blocks += ':BLOCKS_PLAN\nexit /b 0\n:BLOCKS_APPLY\necho RESULT !WP_DRYRUN! !WP_VISUAL_PROFILE! !WP_UWP_MODE!\nfor /l %%n in (1,1,69) do (\nset "key=0%%n"\nfor %%v in (!key:~-2!) do if "!SEL_%%v!"=="1" echo SELECTED %%v\n)\nexit /b 0\n'
            core = '@echo off\nif /i "%~1"==":CONFIRM" exit /b %CONFIRM_RESULT%\nexit /b 0\n'
            main = '@echo off\nsetlocal EnableDelayedExpansion\nchcp 65001 >nul\nset "WP_LIB=%~dp0"\nset "BLK_COUNT=69"\ngoto :CS_DESKTOP\n'
            main += label_body(SOURCE, 'CS_DESKTOP', 'CS_APPLY')
            main += '\n:MODE_PREP\nexit /b %PREP_RESULT%\n:MODE_SUMMARY\nexit /b 0\n:MAIN_MENU\necho STOPPED\nexit /b 0\n:EXIT\necho INVALID\nexit /b 2\n'
            for name, content in [('main.cmd', main), ('blocks.cmd', blocks), ('core.cmd', core)]:
                (root / name).write_bytes(content.replace('\n', '\r\n').encode('utf-8'))
            env = dict(os.environ, WP_DESKTOP_SELECTION=selected, WP_VISUAL_CHOICE=visual,
                       WP_VISUAL_PROFILE='Balanced', WP_DRYRUN=dry, CONFIRM_RESULT=confirm, PREP_RESULT=stop)
            return subprocess.run([os.environ['COMSPEC'], '/d', '/c', str(root / 'main.cmd')], env=env,
                                  capture_output=True, timeout=10, encoding='utf-8', errors='replace')

    def test_preview_and_apply_keep_the_same_blocks(self):
        for dry in ['1', '0']:
            result = self.run_route('12,69', dry=dry)
            self.assertEqual(result.returncode, 0, result.stderr)
            self.assertIn('RESULT ' + dry + ' MotionOnly selective', result.stdout)
            self.assertEqual([line for line in result.stdout.splitlines() if line.startswith('SELECTED ')], ['SELECTED 12', 'SELECTED 69'])

    def test_auto_keeps_existing_appearance(self):
        self.assertIn('RESULT 1 Keep selective', self.run_route('12', visual='Auto').stdout)

    def test_conflict_cannot_apply(self):
        self.assertNotIn('RESULT ', self.run_route('44,53').stdout)

    def test_invalid_selection_cannot_apply(self):
        for selected in ['99', '12&echo INJECTED', '12"', '12,foo', '']:
            result = self.run_route(selected)
            self.assertNotIn('RESULT ', result.stdout, selected)
            self.assertNotIn('INJECTED', result.stdout, selected)

    def test_decline_or_failed_prep_cannot_apply(self):
        self.assertNotIn('RESULT ', self.run_route('12', dry='0', confirm='1').stdout)
        self.assertNotIn('RESULT ', self.run_route('12', stop='1').stdout)


if __name__ == '__main__':
    unittest.main(verbosity=2)
