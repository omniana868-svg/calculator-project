// Feature-rich console calculator
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

class Calculator
{
	private readonly Dictionary<string, int> _precedence = new()
	{
		{"+", 2}, {"-", 2}, {"*", 3}, {"/", 3}, {"%", 3}, {"^", 4}
	};

	private readonly HashSet<string> _rightAssociative = new() { "^" };

	private readonly Dictionary<string, Func<double, double>> _functions = new(StringComparer.OrdinalIgnoreCase)
	{
		{"sin", x => Math.Sin(x)},
		{"cos", x => Math.Cos(x)},
		{"tan", x => Math.Tan(x)},
		{"sqrt", x => Math.Sqrt(x)},
		{"abs", x => Math.Abs(x)},
		{"log", x => Math.Log10(x)},
		{"ln", x => Math.Log(x)},
		{"exp", x => Math.Exp(x)},
		{"round", x => Math.Round(x)},
	};

	public double Memory { get; private set; } = 0.0;
	public double LastAnswer { get; private set; } = 0.0;
	public List<string> History { get; } = new();

	public double Evaluate(string expression)
	{
		if (string.IsNullOrWhiteSpace(expression))
			throw new ArgumentException("Empty expression");

		var tokens = Tokenize(expression);
		var rpn = ToRpn(tokens);
		var result = EvalRpn(rpn);
		LastAnswer = result;
		History.Add($"{expression} = {result}");
		return result;
	}

	private static bool IsIdentifierChar(char c) => char.IsLetter(c) || c == '_';

	private List<string> Tokenize(string expr)
	{
		var s = expr.Trim();
		var tokens = new List<string>();
		for (int i = 0; i < s.Length;)
		{
			char c = s[i];
			if (char.IsWhiteSpace(c)) { i++; continue; }

			if (char.IsDigit(c) || c == '.')
			{
				int j = i;
				while (j < s.Length && (char.IsDigit(s[j]) || s[j] == '.')) j++;
				tokens.Add(s[i..j]);
				i = j;
				continue;
			}

			if (IsIdentifierChar(c))
			{
				int j = i;
				while (j < s.Length && (IsIdentifierChar(s[j]) || char.IsDigit(s[j]))) j++;
				tokens.Add(s[i..j]);
				i = j;
				continue;
			}

			// operators and parentheses
			if ("+-*/^()%,".Contains(c))
			{
				string op = c.ToString();
				// treat unary minus as unary_ (special token)
				if (op == "-")
				{
					// unary if at start, after '(', or after another operator or comma
					if (tokens.Count == 0 || tokens.Last() == "(" || _precedence.ContainsKey(tokens.Last()) || tokens.Last() == ",")
					{
						tokens.Add("u-");
						i++;
						continue;
					}
				}
				tokens.Add(op);
				i++;
				continue;
			}

			throw new ArgumentException($"Unrecognized character '{c}' at position {i}");
		}

		return tokens;
	}

	private List<string> ToRpn(List<string> tokens)
	{
		var output = new List<string>();
		var ops = new Stack<string>();

		foreach (var token in tokens)
		{
			if (double.TryParse(token, NumberStyles.Any, CultureInfo.InvariantCulture, out _))
			{
				output.Add(token);
				continue;
			}

			if (token == "ans") { output.Add("ans"); continue; }

			if (_functions.ContainsKey(token))
			{
				ops.Push(token);
				continue;
			}

			if (token == ",")
			{
				while (ops.Count > 0 && ops.Peek() != "(") output.Add(ops.Pop());
				continue;
			}

			if (_precedence.ContainsKey(token) || token == "u-")
			{
				// token is operator
				while (ops.Count > 0)
				{
					var top = ops.Peek();
					if (top == "(") break;
					if (top == "u-")
					{
						// unary has highest precedence, but keep as stack item
						output.Add(ops.Pop());
						continue;
					}
					if (!_precedence.ContainsKey(top)) break;
					var p1 = token == "u-" ? 5 : _precedence[token];
					var p2 = _precedence[top];
					if (p2 > p1 || (p2 == p1 && !_rightAssociative.Contains(token)))
					{
						output.Add(ops.Pop());
						continue;
					}
					break;
				}
				ops.Push(token);
				continue;
			}

			if (token == "(") { ops.Push(token); continue; }
			if (token == ")")
			{
				while (ops.Count > 0 && ops.Peek() != "(") output.Add(ops.Pop());
				if (ops.Count == 0) throw new ArgumentException("Mismatched parentheses");
				ops.Pop(); // pop '('
				if (ops.Count > 0 && _functions.ContainsKey(ops.Peek())) output.Add(ops.Pop());
				continue;
			}

			throw new ArgumentException($"Unknown token '{token}' in ToRpn");
		}

		while (ops.Count > 0)
		{
			var t = ops.Pop();
			if (t == "(" || t == ")") throw new ArgumentException("Mismatched parentheses");
			output.Add(t);
		}

		return output;
	}

	private double EvalRpn(List<string> rpn)
	{
		var st = new Stack<double>();
		foreach (var token in rpn)
		{
			if (double.TryParse(token, NumberStyles.Any, CultureInfo.InvariantCulture, out var num))
			{
				st.Push(num);
				continue;
			}

			if (token == "ans") { st.Push(LastAnswer); continue; }

			if (token == "u-")
			{
				if (st.Count < 1) throw new ArgumentException("Not enough operands for unary -");
				var v = st.Pop(); st.Push(-v); continue;
			}

			if (_functions.ContainsKey(token))
			{
				if (st.Count < 1) throw new ArgumentException($"Not enough operands for function {token}");
				var a = st.Pop(); st.Push(_functions[token](a));
				continue;
			}

			// binary operators
			if (st.Count < 2) throw new ArgumentException($"Not enough operands for operator {token}");
			var b = st.Pop();
			var a2 = st.Pop();
			double res = token switch
			{
				"+" => a2 + b,
				"-" => a2 - b,
				"*" => a2 * b,
				"/" => a2 / b,
				"%" => a2 % b,
				"^" => Math.Pow(a2, b),
				_ => throw new ArgumentException($"Unsupported operator {token}")
			};
			st.Push(res);
		}

		if (st.Count != 1) throw new ArgumentException("The expression could not be evaluated properly.");
		return st.Pop();
	}

	public void MemoryAdd(double v) => Memory += v;
	public void MemorySub(double v) => Memory -= v;
	public void MemoryClear() => Memory = 0.0;

	public void SaveHistory(string path)
	{
		File.WriteAllLines(path, History);
	}
}

class CalculatorApp
{
	static void PrintHelp()
	{
		Console.WriteLine("Perfect C# Calculator - commands:");
		Console.WriteLine("  :exit            Exit the calculator");
		Console.WriteLine("  :help            Show this help");
		Console.WriteLine("  :history         Show session history");
		Console.WriteLine("  :save <file>     Save history to file");
		Console.WriteLine("  :mem+ <expr>     Add expression result to memory");
		Console.WriteLine("  :mem- <expr>     Subtract expression result from memory");
		Console.WriteLine("  :memr            Recall memory");
		Console.WriteLine("  :memc            Clear memory");
		Console.WriteLine("  Use 'ans' to refer to last answer in expressions.");
		Console.WriteLine("  Supported functions: sin, cos, tan, sqrt, abs, log (base10), ln (natural), exp, round");
		Console.WriteLine("  Operators: + - * / % ^ and parentheses. Use unary minus like -3 or -(2+1).");
	}

	public static void Run()
	{
		var calc = new Calculator();
		Console.WriteLine("Perfect C# Calculator — type :help for commands, :exit to quit.");
		while (true)
		{
			Console.Write("> ");
			var line = Console.ReadLine();
			if (line == null) break;
			line = line.Trim();
			if (line.Length == 0) continue;

			if (line.StartsWith(":"))
			{
				var parts = line.Split(new[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
				var cmd = parts[0].ToLowerInvariant();
				var arg = parts.Length > 1 ? parts[1].Trim() : string.Empty;
				try
				{
					switch (cmd)
					{
						case ":exit": return;
						case ":help": PrintHelp(); break;
						case ":history":
							foreach (var h in calc.History) Console.WriteLine(h);
							break;
						case ":save":
							{
								var path = string.IsNullOrEmpty(arg) ? "history.txt" : arg;
								calc.SaveHistory(path);
								Console.WriteLine($"Saved history to {path}");
							}
							break;
						case ":mem+":
							{
								var v = calc.Evaluate(arg);
								calc.MemoryAdd(v);
								Console.WriteLine($"Memory = {calc.Memory}");
							}
							break;
						case ":mem-":
							{
								var v = calc.Evaluate(arg);
								calc.MemorySub(v);
								Console.WriteLine($"Memory = {calc.Memory}");
							}
							break;
						case ":memr": Console.WriteLine(calc.Memory); break;
						case ":memc": calc.MemoryClear(); Console.WriteLine("Memory cleared"); break;
						default: Console.WriteLine($"Unknown command {cmd}. Use :help"); break;
					}
				}
				catch (Exception ex)
				{
					Console.WriteLine($"Error: {ex.Message}");
				}
				continue;
			}

			try
			{
				var result = calc.Evaluate(line);
				Console.WriteLine(result.ToString(CultureInfo.InvariantCulture));
			}
			catch (Exception ex)
			{
				Console.WriteLine($"Error: {ex.Message}");
			}
		}
	}
}

