// Run from the project root: cscript //nologo Tests/NoteClientValidationChecks.js
// Exercises the shipped unobtrusive regex rule with the actual view-model pattern.
var node = typeof require === "function";
var fs = node ? require("fs") : new ActiveXObject("Scripting.FileSystemObject");
function read(path) {
    if (node) return fs.readFileSync(path, "utf8");
    var file = fs.OpenTextFile(path, 1);
    var value = file.ReadAll();
    file.Close();
    return value;
}
var model = read("GorunumModelleri/RandevuGorunumModelleri.cs");
var pattern = /RegularExpression\(@"([^"]+)"/.exec(model);
if (!pattern) throw new Error("Examination note pattern was not found.");
var library = read("wwwroot/lib/jquery-validation-unobtrusive/dist/jquery.validate.unobtrusive.js");
var method = /\$jQval\.addMethod\("regex", (function[\s\S]*?\n    \})\);/.exec(library);
if (!method) throw new Error("The shipped unobtrusive regex method was not found.");
var validate = eval("(" + method[1] + ")");
var validator = { optional: function () { return false; } };
var cases = [
    ["Genel durum iyi.", true],
    ["Genel durum iyi.\nKontrol onerildi.", true],
    ["\r\nMuayene\r\n", true],
    ["   ", false],
    ["\r\n\t ", false],
    ["\t Muayene \t", true]
];
for (var i = 0; i < cases.length; i++) {
    var actual = !!validate.call(validator, cases[i][0], {}, pattern[1]);
    if (actual !== cases[i][1]) throw new Error("Client validation failed for case " + (i + 1));
}
(node ? console.log : function (s) { WScript.Echo(s); })("PASS: " + cases.length + " note client regex checks (shipped unobtrusive rule).");
