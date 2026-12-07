// Template literals, tagged templates and String.raw.
function tag(strings, ...values) {
    let out = strings[0];
    for (let i = 0; i < values.length; i++) out += '[' + values[i] + ']' + strings[i + 1];
    return out;
}
function run() {
    let length = 0;
    for (let i = 0; i < 100000; i++) {
        const name = 'item' + (i % 100);
        const s = `Name: ${name}, index: ${i}, double: ${i * 2}, flag: ${i % 2 === 0 ? 'even' : 'odd'}`;
        length += s.length;
        if (i % 4 === 0) length += tag`a${i}b${name}c`.length;
        if (i % 16 === 0) length += String.raw`x\n${i}`.length;
    }
    return length;
}
let result = run();

function benchmarkCheck() {
    const actual = JSON.stringify(result);
    if (actual !== "5766861")
        throw new Error('wrong result: ' + actual);
}
