// Regular expressions: test/exec, global and sticky matching, named groups, unicode, lookbehind,
// matchAll, replace with functions, split, the v flag.
function run() {
    let total = 0;
    const text = 'Date: 2026-12-07, Price: $42.50, Email: someone@example.com, Code: ABC-123. '.repeat(20);
    const date = /(?<year>\d{4})-(?<month>\d{2})-(?<day>\d{2})/g;
    for (let round = 0; round < 200; round++) {
        for (const m of text.matchAll(date)) total += +m.groups.year + +m.groups.day;
        total += text.replace(/\$(\d+)\.(\d+)/g, (_, a, b) => a + b).length;
        total += text.split(/[,.:]\s*/).length;
        total += (text.match(/\b[A-Z]{3}-\d+\b/g) || []).length;
        total += /(?<=\$)\d+/.exec(text)[0].length;
        const sticky = /\w+/y;
        sticky.lastIndex = 6;
        total += sticky.test(text) ? sticky.lastIndex : 0;
        total += 'café ☕ 𝒳'.match(/\p{L}/gu).length + /[\p{L}--[a-z]]/v.test('É') + /^\S+@\S+\.\w+$/i.test('a@b.cd');
        total += text.replaceAll('Price', 'Cost').length + RegExp.escape('a.b*c').length;
    }
    return total;
}
let result = run();

function benchmarkCheck() {
    const actual = JSON.stringify(result);
    if (actual !== "8778000")
        throw new Error('wrong result: ' + actual);
}
