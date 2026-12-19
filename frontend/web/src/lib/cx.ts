/**
 * Junta nomes de classe, descartando valores falsos.
 *
 * Existe porque CSS exige classes separadas ("button forest"), nunca
 * strings compostas ("button.forest"). Sem isso, variantes silenciosamente
 * não são aplicadas.
 */
export function cx(
  ...parts: Array<string | false | null | undefined>
): string {
  return parts.filter(Boolean).join(' ')
}
