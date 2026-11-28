using CommunityToolkit.Mvvm.ComponentModel;
using EQX.Core.Communication.CIM.Custom;
using Newtonsoft.Json;
using OpenCvSharp;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace EQX.Core.Recipe
{
    public class RecipeBase : ObservableObject, IRecipe
    {
        public event RecipeChangeEventHandler? RecipeChanging;
        public event RecipeChangeEventHandler? RecipeChanged;

        public int Id { get; internal set; }

        public string Name { get; set; }

        /// <summary>
        /// Added to every Parameter / ECM index of this recipe.
        /// Used when several instances of the same recipe class report to different CIM index ranges.
        /// </summary>
        [JsonIgnore]
        public virtual int CIMIndexOffset => 0;

        /// <summary>
        /// CIM index (Parameter or ECM) of the given property, including <see cref="CIMIndexOffset"/>. -1 if the property is not reported to CIM.
        /// </summary>
        public int GetCIMIndex(string propertyName) => GetParameterIndex(propertyName, this);

        public virtual IRecipe Load()
        {
            return new RecipeBase();
        }

        public virtual void Save() { }

        protected void OnRecipeChanged(object? oldValue, object? newValue, int indexOffset = 0, [CallerMemberName] string? propertyName = null)
        {
            int parameterIndex = GetParameterIndex(propertyName, this, indexOffset);

            var props = this.GetType().GetProperties();
            var prop = props.FirstOrDefault(p => p.Name == propertyName, null);

            RecipeChanged?.Invoke(oldValue, newValue, propertyName, parameterIndex, prop);
        }

        private int GetParameterIndex(string? parameterName, RecipeBase source, int indexOffset = 0)
        {
            int parameterIndex = -1;

            try
            {
                var props = source.GetType().GetProperties();

                var prop = props.FirstOrDefault(p => p.Name == parameterName);
                if (prop == null) return parameterIndex;

                var parameterAttribute = prop.GetCustomAttribute(typeof(ParameterDescriptionAttribute));
                var ecmAttribute = prop.GetCustomAttribute(typeof(ECMParameterDescriptionAttribute));

                if (parameterAttribute != null)
                {
                    if (parameterAttribute is ParameterDescriptionAttribute pdAttribute == false) return parameterIndex;

                    if (pdAttribute.Index <= 0)
                    {
                        throw new Exception($"Parameter '{parameterName}' of Recipe '{source.Name}' has ParameterDescription with Index = '{pdAttribute.Index}' not valid");
                    }

                    parameterIndex = pdAttribute.Index + indexOffset + source.CIMIndexOffset;

                    return parameterIndex;
                }

                else if (ecmAttribute != null)
                {
                    if (ecmAttribute is ECMParameterDescriptionAttribute eAttribute == false) return parameterIndex;

                    if (eAttribute.Index <= 0)
                    {
                        throw new Exception($"Parameter '{parameterName}' of Recipe '{source.Name}' has ECMDescription with Index = '{eAttribute.Index}' not valid");
                    }

                    parameterIndex = eAttribute.Index + indexOffset + source.CIMIndexOffset;

                    return parameterIndex;
                }
            }
            catch
            {

            }

            return parameterIndex;
        }

        protected void OnRecipeChanging(object? oldValue, object? newValue, [CallerMemberName] string? propertyName = null)
        {
            RecipeChanging?.Invoke(oldValue, newValue, propertyName);
        }

        protected bool SetRecipe<T>([NotNullIfNotNull(nameof(newValue))] ref T field, T newValue, int indexOffset = 0, [CallerMemberName] string? propertyName = null)
        {
            // We duplicate the code here instead of calling the overload because we can't
            // guarantee that the invoked SetProperty<T> will be inlined, and we need the JIT
            // to be able to see the full EqualityComparer<T>.Default.Equals call, so that
            // it'll use the intrinsics version of it and just replace the whole invocation
            // with a direct comparison when possible (eg. for primitive numeric types).
            // This is the fastest SetProperty<T> overload so we particularly care about
            // the codegen quality here, and the code is small and simple enough so that
            // duplicating it still doesn't make the whole class harder to maintain.
            if (EqualityComparer<T>.Default.Equals(field, newValue))
            {
                return false;
            }

            OnRecipeChanging(field, newValue, propertyName);

            T backup = field;
            field = newValue;

            OnRecipeChanged(backup, newValue, indexOffset, propertyName);
            OnPropertyChanged(propertyName);

            return true;
        }
    }
}
