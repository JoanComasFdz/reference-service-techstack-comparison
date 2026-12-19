package com.joancomasfdz.performancetest;

/**
 * The answer to POST /instrument-status: the id of the stored row.
 *
 * @param id the generated id of the stored instrument status
 */
public record CreatedInstrumentStatus(Integer id) {
}
