// Optional chaining, nullish coalescing, logical assignment.
function run() {
    let total = 0;
    const items = [];
    for (let i = 0; i < 1000; i++)
        items.push(i % 3 === 0 ? null : { value: i, nested: i % 2 ? { deep: { x: i } } : undefined, fn: i % 5 ? () => 1 : undefined });
    for (let round = 0; round < 100; round++) {
        for (const item of items) {
            total += item?.value ?? 0;
            total += item?.nested?.deep?.x ?? -1;
            total += item?.fn?.() ?? 0;
            total += item?.['value'] ?? 0;
        }
        const options = { a: 0, b: null, c: 'x' };
        options.a ||= 5; options.b ??= 6; options.c &&= 'y';
        total += options.a + options.b + options.c.length;
    }
    return total;
}
let result = run();

function benchmarkCheck() {
    const actual = JSON.stringify(result);
    if (actual !== "83154500")
        throw new Error('wrong result: ' + actual);
}
