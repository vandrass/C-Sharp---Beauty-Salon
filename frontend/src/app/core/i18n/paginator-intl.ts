import { Injectable } from '@angular/core';
import { MatPaginatorIntl } from '@angular/material/paginator';
import { translate } from './i18n';

/** Material's paginator texts ("Items per page", "1 – 10 of 42") in the active language. */
@Injectable()
export class TranslatedPaginatorIntl extends MatPaginatorIntl {
  override itemsPerPageLabel = translate('paginator.itemsPerPage');
  override nextPageLabel = translate('paginator.next');
  override previousPageLabel = translate('paginator.previous');
  override firstPageLabel = translate('paginator.first');
  override lastPageLabel = translate('paginator.last');

  override getRangeLabel = (page: number, pageSize: number, length: number): string => {
    if (length === 0 || pageSize === 0) {
      return translate('paginator.range', { from: 0, to: 0, total: length });
    }
    const from = page * pageSize;
    const to = Math.min(from + pageSize, length);
    return translate('paginator.range', { from: from + 1, to, total: length });
  };
}
