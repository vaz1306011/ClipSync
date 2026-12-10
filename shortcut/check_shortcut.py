"""Static checks for shortcut/ClipSync.shortcut against the Windows server
(and for the README's share link and its QR code).

The shortcut can't run outside an iPhone, but many of its bugs are visible in
the file itself: a variable wired to an action that runs later, a GET that
still carries a request body, a header or path the server doesn't know.

Usage: python shortcut/check_shortcut.py [shortcut] [server .cs dir]
Exits 1 and lists the problems when any check fails.
"""
import plistlib
import re
import sys
from pathlib import Path
from urllib.parse import unquote

ROOT = Path(__file__).resolve().parent.parent
SHORTCUT = Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / 'shortcut' / 'ClipSync.shortcut'
SERVER = Path(sys.argv[2]) if len(sys.argv) > 2 else ROOT / 'src' / 'ClipSync.WindowsApp' / 'Server'

PREFIX = 'is.workflow.actions.'
problems = []


def fail(index, message):
    problems.append(f'#{index + 1}: {message}' if index is not None else message)


def ident(action):
    return action['WFWorkflowActionIdentifier'].removeprefix(PREFIX)


def params(action):
    return action.get('WFWorkflowActionParameters', {})


def output_refs(value):
    """Every ActionOutput UUID referenced anywhere inside a parameter value."""
    if isinstance(value, dict):
        if value.get('Type') == 'ActionOutput' and 'OutputUUID' in value:
            yield value['OutputUUID']
        for v in value.values():
            yield from output_refs(v)
    elif isinstance(value, list):
        for v in value:
            yield from output_refs(v)


def text_of(token):
    """The literal text of a WFTextTokenString, with variables as {name}."""
    if not isinstance(token, dict):
        return token if isinstance(token, str) else ''
    value = token.get('Value', token)
    if isinstance(value, str):
        return value
    text = value.get('string', '')
    for rng, attachment in sorted(value.get('attachmentsByRange', {}).items(),
                                  key=lambda kv: -int(kv[0].strip('{}').split(',')[0])):
        pos = int(rng.strip('{}').split(',')[0])
        name = attachment.get('VariableName') or attachment.get('OutputName') or attachment.get('Type')
        text = text[:pos] + '{' + str(name) + '}' + text[pos + 1:]
    return text


def headers(action):
    items = params(action).get('WFHTTPHeaders', {}).get('Value', {}).get('WFDictionaryFieldValueItems', [])
    return {text_of(i['WFKey']): text_of(i['WFValue']) for i in items}


def server_source():
    return '\n'.join(p.read_text(encoding='utf-8') for p in sorted(SERVER.glob('*.cs')))


def main():
    workflow = plistlib.loads(SHORTCUT.read_bytes())
    actions = workflow['WFWorkflowActions']
    source = server_source()

    # 1. if / repeat / menu blocks open and close in order.
    stack = []
    for i, a in enumerate(actions):
        p = params(a)
        mode = p.get('WFControlFlowMode')
        if mode is None:
            continue
        group = p.get('GroupingIdentifier')
        if mode == 0:
            stack.append((group, i))
        elif not stack or stack[-1][0] != group:
            fail(i, f'{ident(a)} closes or continues a block that is not the innermost open one')
        elif mode == 2:
            stack.pop()
    for group, i in stack:
        fail(i, f'{ident(actions[i])} is never closed')

    # 2. Variables come from actions that exist and have already run.
    position = {params(a)['UUID']: i for i, a in enumerate(actions) if 'UUID' in params(a)}
    for i, a in enumerate(actions):
        for uuid in output_refs(params(a)):
            if uuid not in position:
                fail(i, f'{ident(a)} uses the output of an action that does not exist')
            elif position[uuid] >= i:
                fail(i, f'{ident(a)} uses the output of #{position[uuid] + 1} '
                        f'({ident(actions[position[uuid]])}), which runs later')

    # 3. Requests to the Windows server.
    routes = set(re.findall(r'Map(?:Get|Post)\("([^"]+)"', source))
    known_headers = set(re.findall(r'const string \w+Header = "([^"]+)"', source))
    auth = re.search(r'const string AuthHeader = "([^"]+)"', source).group(1)
    share = re.search(r'const string ShareHeader = "([^"]+)"', source)
    share = share and share.group(1)
    if not share:
        fail(None, 'the server has no ShareHeader')
    # The share sheet branch is the if that tests the shortcut's input.
    share_group = next((params(a).get('GroupingIdentifier') for a in actions
                        if ident(a) == 'conditional' and params(a).get('WFControlFlowMode') == 0
                        and 'ExtensionInput' in str(params(a).get('WFInput'))), None)
    if not share_group:
        fail(None, 'share sheet branch not found')
    in_share_branch = False
    for i, a in enumerate(actions):
        if share_group and params(a).get('GroupingIdentifier') == share_group:
            in_share_branch = params(a).get('WFControlFlowMode') == 0
        if ident(a) != 'downloadurl':
            continue
        p = params(a)
        url = text_of(p.get('WFURL'))
        method = p.get('WFHTTPMethod', 'GET')
        if method == 'GET' and ('WFRequestVariable' in p or 'WFHTTPBodyType' in p):
            # iOS counts the body as sharing it, every time: a photo on the
            # clipboard got the shortcut stopped after ~20 polls.
            fail(i, f'GET {url} carries a request body')
        if not url.startswith('{url}'):
            continue
        path = url.removeprefix('{url}')
        if path not in routes:
            fail(i, f'{method} {path}: the server has no such route ({", ".join(sorted(routes))})')
        sent = headers(a)
        if share and share_group and method == 'POST' and path == '/clipboard':
            if in_share_branch and sent.get(share) != '1':
                fail(i, f'share sheet upload does not send {share}: 1')
            elif not in_share_branch and share in sent:
                fail(i, f'clipboard sync must not send {share}')
        if sent.get(auth) != '{key}':
            fail(i, f'{method} {path} does not send {auth}: {{key}}')
        for name in sent:
            if name.startswith('X-') and name not in known_headers:
                fail(i, f'{method} {path} sends {name}, which the server never reads')

    # 4. Versions that must move together.
    minimum = int(re.search(r'MinShortcutVersion = (\d+);', source).group(1))
    version_var = [i for i, a in enumerate(actions)
                   if ident(a) == 'setvariable' and params(a).get('WFVariableName') == 'shortcutVersion']
    if not version_var:
        fail(None, 'shortcutVersion is never set')
    else:
        number = actions[version_var[0] - 1]
        if ident(number) != 'number':
            fail(version_var[0], 'shortcutVersion is not set from a number action')
        elif int(params(number).get('WFNumberActionNumber')) < minimum:
            fail(version_var[0] - 1, f'shortcutVersion {params(number).get("WFNumberActionNumber")} '
                                     f'is below the server\'s MinShortcutVersion {minimum}')

    # 5. The OTP separator matches OtpInbox.Separator.
    separator = re.search(r'Separator = "([^"]+)"', source).group(1)
    for i, a in enumerate(actions):
        if ident(a) == 'text.combine' and separator not in str(params(a).get('WFTextCustomSeparator', '')):
            fail(i, f'messages are joined without {separator}')

    # 6. The README's share link and its QR code (a QuickChart URL) point to the same shortcut.
    readme = (ROOT / 'README.md').read_text(encoding='utf-8')
    link_ids = re.findall(r'https://www\.icloud\.com/shortcuts/([0-9a-f]{32})', readme)
    # Decode the QR code's text parameter, so any valid encoding (or none) is accepted.
    qr_texts = [unquote(t) for t in re.findall(r'quickchart\.io/qr\?text=([^&"\s)]+)', readme)]
    qr_ids = [m.group(1) for t in qr_texts
              if (m := re.fullmatch(r'https://www\.icloud\.com/shortcuts/([0-9a-f]{32})', t))]
    if not link_ids:
        fail(None, 'README.md has no iCloud share link')
    elif not qr_ids:
        fail(None, 'README.md has no QR code for the share link')
    elif set(qr_ids) != {link_ids[0]}:
        fail(None, f'README.md: the QR code opens {", ".join(sorted(set(qr_ids)))}, the link is {link_ids[0]}')

    # 7. The settings window's about page shows the same share link as the README.
    app_source = (SERVER.parent / 'PairingQrCode.cs').read_text(encoding='utf-8')
    app_link = re.search(r'ShortcutShareLink = "https://www\.icloud\.com/shortcuts/([0-9a-f]{32})"', app_source)
    if not app_link:
        fail(None, 'PairingQrCode.cs has no ShortcutShareLink')
    elif link_ids and app_link.group(1) != link_ids[0]:
        fail(None, f'PairingQrCode.ShortcutShareLink is {app_link.group(1)}, the README link is {link_ids[0]}')

    # 8. Every file location is "On My iPhone" by its File Provider domain, which
    #    resolves on any device, any iOS version and with iCloud Drive off: an
    #    absolute path only exists on the device that saved it, LocalStorage
    #    without the domain fails before iOS 27, and the Shortcuts folder needs
    #    iCloud Drive.
    for i, a in enumerate(actions):
        for key in ('WFFolder', 'WFFile'):
            target = params(a).get(key)
            if not isinstance(target, dict) or 'fileLocation' not in target:
                continue
            location = target['fileLocation']
            if (location.get('WFFileLocationType') != 'LocalStorage'
                    or location.get('fileProviderDomainID') != 'com.apple.FileProvider.LocalStorage'):
                fail(i, f'{ident(a)} {key} is not "On My iPhone" by its File Provider domain: {location}')

    if problems:
        print(f'{SHORTCUT.name}: {len(problems)} problem(s)')
        for problem in problems:
            print('  ' + problem)
        return 1
    print(f'{SHORTCUT.name}: {len(actions)} actions, all checks passed')
    return 0


if __name__ == '__main__':
    sys.exit(main())
