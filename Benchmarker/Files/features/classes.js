// Classes: constructors, methods, accessors, static members, inheritance and super calls.
class Shape {
    constructor(name) { this.name = name; }
    area() { return 0; }
    get description() { return this.name + ':' + this.area(); }
    static create(kind, size) { return kind === 0 ? new Square(size) : new Circle(size); }
}
class Square extends Shape {
    constructor(side) { super('square'); this.side = side; }
    area() { return this.side * this.side; }
}
class Circle extends Shape {
    constructor(radius) { super('circle'); this._radius = radius; }
    get radius() { return this._radius; }
    set radius(value) { this._radius = value; }
    area() { return Math.round(3 * this._radius * this._radius); }
    get description() { return 'round ' + super.description; }
}
class Counter {
    static instances = 0;
    count = 0;
    constructor() { Counter.instances++; }
    increment() { this.count++; return this; }
}
function run() {
    let total = 0, length = 0;
    for (let i = 0; i < 100000; i++) {
        const shape = Shape.create(i % 2, i % 10);
        total += shape.area();
        if (shape instanceof Circle) shape.radius = shape.radius + 1;
        if (i % 10 === 0) length += shape.description.length;
    }
    let counts = 0;
    for (let i = 0; i < 20000; i++)
        counts += new Counter().increment().increment().count;
    return [total, length, counts, Counter.instances];
}
let result = run();

function benchmarkCheck() {
    const actual = JSON.stringify(result);
    if (actual !== "[6150000,80000,40000,20000]")
        throw new Error('wrong result: ' + actual);
}
