// String methods: slicing, searching, case conversion, padding, trimming, normalization,
// code points, concatenation and joining.
function run() {
    let total = 0;
    const words = ['alpha', 'Beta', 'gamma', 'DELTA', 'epsilon', ' spaced ', 'ünïcödé', '𝒳𝒴'];
    for (let round = 0; round < 3000; round++) {
        let s = '';
        for (const w of words) {
            s += w.toUpperCase() + w.toLowerCase().trim().padStart(10, '.').padEnd(12, '-');
            total += w.indexOf('a') + w.lastIndexOf('a') + (w.includes('ta') ? 1 : 0) + (w.startsWith('al') ? 1 : 0);
            total += w.at(-1).length + w.codePointAt(0) % 100 + w.normalize('NFD').length;
        }
        total += s.length + s.slice(5, 50).length + s.substring(10, 20).length + s.split('-').length;
        total += words.join(', ').length + 'abc'.repeat(10).length + 'a,b,,c'.split(',').length;
        total += String.fromCodePoint(0x1F600).length + 'abc'.localeCompare('abd') + 'x'.concat('y', 'z').length;
        if (round % 100 === 0) total += [...'a𝒳b'].length + 'a\uD800b'.isWellFormed();
    }
    return total;
}
let result = run();

function benchmarkCheck() {
    const actual = JSON.stringify(result);
    if (actual !== "2364090")
        throw new Error('wrong result: ' + actual);
}
