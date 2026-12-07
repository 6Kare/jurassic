// JSON.parse and JSON.stringify, with reviver, replacer and indentation.
function run() {
    const data = { items: [] };
    for (let i = 0; i < 500; i++)
        data.items.push({ id: i, name: 'item ' + i, price: i * 1.25, tags: ['a', 'b', 'c'], active: i % 2 === 0, meta: { created: '2026-01-01', nested: [1, 2, { x: null }] } });
    let total = 0;
    for (let round = 0; round < 20; round++) {
        const text = JSON.stringify(data);
        const parsed = JSON.parse(text);
        total += text.length + parsed.items.length;
        total += JSON.stringify(parsed.items.slice(0, 50), null, 2).length;
        total += JSON.stringify(parsed, (k, v) => k === 'tags' ? undefined : v).length;
        const revived = JSON.parse(text, (k, v) => typeof v === 'number' ? v + 1 : v);
        total += revived.items[10].id;
    }
    return total;
}
let result = run();

function benchmarkCheck() {
    const actual = JSON.stringify(result);
    if (actual !== "2795300")
        throw new Error('wrong result: ' + actual);
}
