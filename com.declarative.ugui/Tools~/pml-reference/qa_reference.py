#!/usr/bin/env python3
"""Specialized local reconstruction of help/basis/qa01.pml + in03.pml.
Not a general PML interpreter; never distribute the extracted text/art.
"""
import re
from html import escape
from pathlib import Path
from zipfile import ZipFile

def read_questions(archive):
    with ZipFile(archive) as z:
        def read(suffix):
            names = [n for n in z.namelist() if n.endswith(suffix)]
            if len(names) != 1:
                raise ValueError(f'{suffix}: expected one source, got {len(names)}')
            return z.read(names[0]).decode('cp932')
        layout = read('/help/basis/qa01.pml')
        data = read('/help/basis/in03.pml')
    for required in ('name="sl"', "name=\"'scr'+$m\"", 'name="tb_a"', '$qac[$l]'):
        if required not in layout:
            raise ValueError('Unsupported qa01 layout: ' + required)
    def array(name):
        pattern = r'<array name="' + re.escape(name) + r'">(.*?)</array>'
        return re.search(pattern, data, re.S).group(1)
    categories = re.findall(r'"([^"]*)"', array('$ar_pd'))
    counts = [int(n) for n in re.findall(r'"(\d+)"', array('$nwd'))]
    questions = re.findall(r'<array>"(\d+)","([^"]*)"</array>', data)
    answers = re.findall(r'<record>"(.*?)"</record>', data, re.S)
    if (len(categories) != len(counts) or len(categories) + 1 > 8
            or sum(counts) != len(questions) or len(questions) != len(answers)
            or len(questions) > 32 or not questions):
        raise ValueError('Unexpected category/record counts or native presentation limits exceeded')
    groups = []
    offset = 0
    for name, count in zip(categories, counts):
        groups.append((name, [(questions[j][1], answers[j]) for j in range(offset, offset + count)]))
        offset += count
    return groups

def rich_answer(raw):
    # Only known constructs are lowered. Keep line breaks and use a visible
    # square symbol for the cancel icon; no untrusted TMP markup is passed through.
    raw = re.sub(r'\r?\n', '', raw)
    raw = raw.replace('&image=btcancel;', '□').replace('&br;', '\n')
    if re.search(r'&[A-Za-z]+[=;]', raw):
        raise ValueError('Unknown inline PML construct in answer')
    return escape(raw, quote=False).replace('\n', '&lt;br&gt;')

def render(template, groups):
    def replace_block(text, name, value):
        pattern = r'(<!-- ' + name + r' BEGIN -->).*?(<!-- ' + name + r' END -->)'
        result, count = re.subn(pattern, lambda m: m[1] + '\n' + value + '\n' + m[2], text, flags=re.S)
        if count != 1:
            raise ValueError('Missing/duplicate template section: ' + name)
        return result
    options = ['<option value="menu">メニュー</option>']
    pages, modals = [], []
    n = 0
    for index, (name, rows) in enumerate(groups):
        options.append(f'<option value="group{index}">{escape(name)}</option>')
        buttons = []
        for question, answer in rows:
            q = f'q{n}'
            n += 1
            title = escape(re.sub(r'[ \u3000]+', ' ', question).strip())
            buttons.append(f'<button id="{q}" class="question" open-modal="{q}Answer" click-sound="GuideClick.wav"><image id="{q}Mark" src="QaPoint.png" style="width: 18; height: 18"/><text id="{q}Label" class="question-label" wrap="true">{title}</text></button>')
            modals.append(f'''<modal id="{q}Answer" class="answer" enabled="false" dismissable="true" modal-duration="0.15">
  <panel id="{q}Heading" class="answer-heading"><image id="{q}Q" src="QaQuestion.png" style="width: 25; height: 25"/><text id="{q}Title" class="question-label" wrap="true">{title}</text></panel>
  <panel id="{q}Body" class="answer-body"><image id="{q}A" src="QaAnswer.png" style="width: 25; height: 23"/><scroll id="{q}Scroll" class="answer-scroll"><text id="{q}Copy" class="copy" rich="true" wrap="true" valign="top">{rich_answer(answer)}</text></scroll></panel>
  <button id="{q}Back" class="back" close-modal="{q}Answer" click-sound="GuideClick.wav">戻る</button>
</modal>''')
        pages.append(f'<page id="group{index}" class="question-page"><scroll id="list{index}" class="question-list">{"".join(buttons)}</scroll></page>')
    template = replace_block(template, 'OPTIONS', '\n'.join(options))
    template = replace_block(template, 'GROUPS', '\n'.join(pages))
    template = replace_block(template, 'ANSWERS', '\n'.join(modals))
    return (template.replace('name="QuestionGuide"', 'name="LocalQuestionGuide"')
            .replace('Questions and answers', '困ったときは')
            .replace('Choose a category, then select a question.', 'メニューから項目を選択してください。')
            .replace('Select a category to view its questions.', 'メニューから項目を選択してください。'))
