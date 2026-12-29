// PreToolUse hook. Blocks edits to generated SQL and secret files, and shell commands that read secrets or wipe data.
// Exit 0 = continue, exit 2 = block (reason on stderr). It reads only its input: no files, no network.
// It prevents accidents. It is not a security boundary: a program can still open a file by itself.
'use strict';

const GENERATED = '(?:02_tables|03_routines|install_all)\\.sql';

function block(reason) {
  process.stderr.write(`Blocked by .claude/hooks/guard.js: ${reason}\n`);
  process.exit(2);
}

function checkFile(filePath) {
  const path = filePath.replace(/\\/g, '/').toLowerCase();
  const name = path.split('/').pop();

  if (new RegExp(`/crmapi/database/${GENERATED}$`).test(path)) {
    block(`${name} is generated. Edit database/tables or database/routines and run database/build.ps1.`);
  }
  if (/^\.env/.test(name) || /\.(pem|pfx|p12|key)$/.test(name) || name === 'appsettings.local.json'
      || /\/(\.ssh|\.azure|usersecrets)\//.test(path)) {
    block(`${name} may hold secrets. The user must change it.`);
  }
}

function checkCommand(original) {
  // Names that are only mentioned, not opened: --exclude patterns and plain commit messages.
  const command = original
    .replace(/--exclude(?:-dir)?[= ](?:"[^"$`]*"|'[^']*'|[^\s"'$`]+)/g, ' ')
    .replace(/(\bgit\b[^|;&\n]*\bcommit\b[^|;&\n]*?\s-[a-z]*m\s+)(?:"[^"$`]*"|'[^']*')/g, '$1');

  const rules = [
    [/(?:^|[\s"'`=\/\\<>(:,@])\.env(?:[.*?\w-]*)(?=$|[\s"'`|;&)<>,:])/i, 'it names a .env file, which may hold secrets.'],
    [/usersecrets[\\/]|[\\/]\.azure[\\/]|\bid_(?:rsa|dsa|ecdsa|ed25519)\b(?!\.pub)|\.(?:pem|pfx|p12)\b|appsettings\.local\.json/i,
      'it names a key, certificate or secrets file.'],
    [/\buser-secrets\b[^|;&\n]*\blist\b/i, 'it prints the .NET user secrets.'],
    [/\bkeyvault\s+secret\s+(?:show|download|backup)\b/i, 'it prints or copies a Key Vault secret.'],
    [/\bdocker(?:\s+|-)compose\b[^|;&\n]*\sconfig\b/i, 'it prints the passwords filled in from .env.'],
    [/\bdocker(?:\s+|-)compose\b[^|;&\n]*\sdown\b[^|;&\n]*\s(?:-v|--volumes)\b/i, 'it deletes the database volume.'],
    [/\bdocker\s+volume\s+(?:rm|remove|prune)\b/i, 'it deletes database volumes.'],
    [/\b(?:psql|docker)\b[^\n]*99_reset_dev|99_reset_dev[^\n]*\|[^\n]*\b(?:psql|docker)\b/i, 'it runs the script that deletes the whole database.'],
    [new RegExp(`>\\s*["']?[^\\s"'|;&<>]*${GENERATED}`, 'i'), 'it writes to a generated SQL file. Run database/build.ps1 instead.'],
    [new RegExp(`\\b(?:tee|sed\\s+(?:-\\S+\\s+)*-i|perl\\s+-\\S*i|Set-Content|Add-Content|Out-File|Clear-Content|rm|del|Remove-Item)\\b[^|;&\\n]*${GENERATED}`, 'i'),
      'it changes a generated SQL file. Run database/build.ps1 instead.'],
    [new RegExp(`\\b(?:cp|mv|copy|move|Copy-Item|Move-Item)\\b[^|;&\\n]*\\s["']?[^\\s"']*${GENERATED}["']?\\s*(?:$|[|;&\\n])`, 'i'),
      'it overwrites a generated SQL file. Run database/build.ps1 instead.'],
  ];
  for (const [pattern, reason] of rules) {
    if (pattern.test(command)) block(reason);
  }

  // Permission rules match only the plain form of a command. These also catch a full path, options first and "bash -c".
  // START is where a command can begin, so "grep psql README.md" does not ask.
  const START = '(?:^|[|;&\\n(`{"\']|\\b(?:sudo|xargs|then|do|cmd(?:\\.exe)?\\s+/[cC])\\s)\\s*(?:\\w+=(?:"[^"]*"|\'[^\']*\'|\\S*)\\s+)*["\']?(?:[^"\'|;&\\n]*[\\\\/])?';
  const GIT = `${START}git(?:\\.exe)?["']?\\s+(?:-[cC]\\s+(?:"[^"]*"|'[^']*'|\\S+)\\s+|--?[\\w-]+(?:=\\S+)?\\s+)*`;
  const askRules = [
    [`${GIT}push\\b`, '', 'git push publishes code. Once the deploy workflows exist, a push to main also deploys.'],
    [`${GIT}(?:reset\\s[^|;&\\n]*--hard|clean\\b|checkout\\s[^|;&\\n]*(?:--\\s|-f\\b|--force\\b|\\.\\s*$)|restore\\b|stash\\s+(?:drop|clear)\\b|branch\\s+-D\\b)`, '',
      'this git command can discard work that was not committed or pushed.'],
    [`${START}(?:psql|dropdb|dropuser|pg_restore|pg_ctl|pg_resetwal|initdb)(?:\\.exe)?["']?(?=\\s|$)`, 'i', 'it works directly on a PostgreSQL server.'],
    [`${START}rm(?=\\s)[^|;&\\n]*\\s(?:-[a-zA-Z]*[rR]|--recursive)`, '', 'it deletes a whole folder.'],
    [`${START}(?:Remove-Item|ri|rd|rmdir|del|erase)(?=\\s)[^|;&\\n]*\\s(?:-r(?:e[a-z]*)?|/s)\\b`, 'i', 'it deletes a whole folder.'],
    [`${START}find\\s[^|;&\\n]*\\s-(?:delete|exec\\s+rm)\\b`, '', 'it deletes every file it finds.'],
  ];
  for (const [pattern, flags, reason] of askRules) {
    if (new RegExp(pattern, flags).test(command)) {
      process.stdout.write(JSON.stringify({
        hookSpecificOutput: { hookEventName: 'PreToolUse', permissionDecision: 'ask', permissionDecisionReason: reason },
      }));
      return;
    }
  }
}

let text = '';
process.stdin.setEncoding('utf8');
process.stdin.on('data', (chunk) => { text += chunk; });
process.stdin.on('end', () => {
  let input;
  try {
    input = JSON.parse(text.replace(/^\uFEFF/, ''));
  } catch {
    block('the hook input is not valid JSON.');
  }
  const tool = input.tool_input || {};
  const filePath = tool.file_path || tool.notebook_path;
  if (typeof filePath === 'string') checkFile(filePath);
  if (typeof tool.command === 'string') checkCommand(tool.command);
});
