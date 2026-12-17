using System;

namespace ImageK.Macros
{
    public class ExtensionDescriptor
    {
        public string name;
        public int[] argTypes;
        public MacroExtension handler;

        public ExtensionDescriptor(string theName, int[] theArgTypes, MacroExtension theHandler)
        {
            name = theName;
            argTypes = theArgTypes;
            handler = theHandler;
        }

        public static ExtensionDescriptor newDescriptor(string theName, MacroExtension theHandler, int[] types)
        {
            int[] argTypes = new int[types.Length];
            for (int i = 0; i < types.Length; ++i)
                argTypes[i] = types[i];
            return new ExtensionDescriptor(theName, argTypes, theHandler);
        }

        public static ExtensionDescriptor newDescriptor(string theName, MacroExtension theHandler)
        {
            return newDescriptor(theName, theHandler, Array.Empty<int>());
        }

        public static ExtensionDescriptor newDescriptor(string theName, MacroExtension theHandler, int type)
        {
            return newDescriptor(theName, theHandler, new[] { type });
        }

        public static ExtensionDescriptor newDescriptor(string theName, MacroExtension theHandler, int t1, int t2)
        {
            return newDescriptor(theName, theHandler, new[] { t1, t2 });
        }

        public static ExtensionDescriptor newDescriptor(string theName, MacroExtension theHandler, int t1, int t2, int t3)
        {
            return newDescriptor(theName, theHandler, new[] { t1, t2, t3 });
        }

        public static ExtensionDescriptor newDescriptor(string theName, MacroExtension theHandler, int t1, int t2, int t3, int t4)
        {
            return newDescriptor(theName, theHandler, new[] { t1, t2, t3, t4 });
        }

        public static bool isOptionalArg(int argType) => (argType & MacroExtension.ARG_OPTIONAL) == MacroExtension.ARG_OPTIONAL;
        public static bool isOutputArg(int argType) => (argType & MacroExtension.ARG_OUTPUT) == MacroExtension.ARG_OUTPUT;
        public static int getRawType(int argType) => argType & ~(MacroExtension.ARG_OUTPUT | MacroExtension.ARG_OPTIONAL);

        public static string getTypeName(int argType)
        {
            return getRawType(argType) switch
            {
                MacroExtension.ARG_STRING => "string",
                MacroExtension.ARG_NUMBER => "number",
                MacroExtension.ARG_ARRAY => "array",
                _ => "unknown",
            };
        }

        private static string getVariableTypename(int type)
        {
            return type switch
            {
                Variable.STRING => "string",
                Variable.VALUE => "number",
                Variable.ARRAY => "array",
                _ => "unknown",
            };
        }

        private static object?[] convertArray(Variable[]? array)
        {
            if (array == null) return Array.Empty<object?>();
            object?[] oArray = new object?[array.Length];
            for (int i = 0; i < array.Length; ++i)
            {
                switch (array[i].getType())
                {
                    case Variable.STRING:
                        oArray[i] = array[i].getString();
                        break;
                    case Variable.VALUE:
                        oArray[i] = array[i].getValue();
                        break;
                    case Variable.ARRAY:
                        oArray[i] = convertArray(array[i].getArray());
                        break;
                    default:
                        oArray[i] = null;
                        break;
                }
            }
            return oArray;
        }

        internal Variable[]? parseArgumentList(Functions func)
        {
            Interpreter interp = func.interp;
            Variable[] vArray = new Variable[argTypes.Length];
            int i = 0;
            do
            {
                if (i >= argTypes.Length)
                {
                    interp.error("too many arguments (expected " + argTypes.Length + ")");
                    return null;
                }
                bool output = isOutputArg(argTypes[i]);
                Variable v;
                if (output)
                {
                    v = func.getVariable();
                }
                else
                {
                    v = new Variable();
                    switch (getRawType(argTypes[i]))
                    {
                        case MacroExtension.ARG_STRING:
                            v.setString(func.getString());
                            break;
                        case MacroExtension.ARG_NUMBER:
                            v.setValue(interp.getExpression());
                            break;
                        case MacroExtension.ARG_ARRAY:
                            v.setArray(func.getArray());
                            break;
                    }
                }
                vArray[i] = v;
                ++i;
                interp.getToken();
            } while (interp.token == ',');

            if (interp.token != ')')
                interp.error("')' expected");

            if (i < argTypes.Length && !isOptionalArg(argTypes[i]))
                interp.error("too few arguments, expected " + argTypes.Length + " but found " + i);

            return vArray;
        }

        public static object? convertVariable(Interpreter interp, int rawType, Variable? var)
        {
            int type = getRawType(rawType);
            bool output = isOutputArg(rawType);
            if (var == null) return null;

            switch (type)
            {
                case MacroExtension.ARG_STRING:
                    if (!output && var.getType() != Variable.STRING)
                    {
                        interp.error("Expected string, but variable type is " + getVariableTypename(var.getType()));
                        return null;
                    }
                    if (output)
                        return new[] { var.getString() ?? "" };
                    return var.getString();
                case MacroExtension.ARG_NUMBER:
                    if (var.getType() != Variable.VALUE)
                    {
                        interp.error("Expected number, but variable type is " + getVariableTypename(var.getType()));
                        return null;
                    }
                    if (output)
                        return new[] { var.getValue() };
                    return var.getValue();
                case MacroExtension.ARG_ARRAY:
                    if (var.getType() != Variable.ARRAY)
                    {
                        interp.error("Expected array, but variable type is " + getVariableTypename(var.getType()));
                        return null;
                    }
                    return convertArray(var.getArray());
                default:
                    interp.error("Unknown descriptor type " + type + " (" + rawType + ")");
                    return null;
            }
        }

        public static void convertOutputType(Variable variable, object? obj)
        {
            if (obj is string[] str && str.Length > 0)
            {
                variable.setString(str[0]);
            }
            else if (obj is double[] dbl && dbl.Length > 0)
            {
                variable.setValue(dbl[0]);
            }
            else if (obj is object?[] arr)
            {
                Variable[] vArr = new Variable[arr.Length];
                for (int i = 0; i < arr.Length; ++i)
                {
                    vArr[i] = new Variable();
                    convertOutputType(vArr[i], arr[i]);
                }
                variable.setArray(vArr);
            }
        }

        public string? dispatch(Functions func)
        {
            Interpreter interp = func.interp;
            if (argTypes.Length == 0)
            {
                interp.getParens();
                return handler.handleExtension(name, Array.Empty<object?>());
            }
            interp.getLeftParen();

            Variable[]? vArgs = null;
            int next = interp.nextToken();
            if (next != ')')
                vArgs = parseArgumentList(func);
            else
                interp.getRightParen();

            if (vArgs == null && argTypes.Length > 0)
            {
                interp.error("Argument expected");
                return null;
            }

            object?[] args = new object?[argTypes.Length];
            for (int i = 0; i < argTypes.Length; ++i)
            {
                if (i >= vArgs!.Length || vArgs[i] == null)
                {
                    if (!isOptionalArg(argTypes[i]))
                    {
                        interp.error("Expected argument " + (i + 1) + " of type " + getTypeName(argTypes[i]));
                        return null;
                    }
                    break;
                }
                args[i] = convertVariable(interp, argTypes[i], vArgs[i]);
            }

            string? retVal = handler.handleExtension(name, args);
            for (int i = 0; i < argTypes.Length; ++i)
            {
                if (i >= vArgs!.Length || vArgs[i] == null) break;
                if (isOutputArg(argTypes[i]))
                    convertOutputType(vArgs[i], args[i]);
            }
            return retVal;
        }
    }
}
